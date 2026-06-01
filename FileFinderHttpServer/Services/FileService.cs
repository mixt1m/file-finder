using FileFinderHttpServer.Models;
using FileFinderHttpServer.Repositories;
using FileFinderHttpServer.Services.Indexing;
using FileFinderHttpServer.Services.Storage;
using FileFinderHttpServer.Services.TextExtraction;
using System.Linq;
using System.IO;

namespace FileFinderHttpServer.Services;

public sealed class FileService(
    FileRecordsRepository repository,
    FileStorageService storage,
    IFileIndexService index,
    DriveStorageService driveStorage,
    UserIndexSnapshotService indexSnapshots,
    ExtractorFactory extractorFactory,
    FileEventsRepository fileEvents)
{
    private const long MaxUploadBytes = 25 * 1024 * 1024;

    public async Task<FileItem> UploadAsync(UsersRepository.UserRow user, string originalName, string? folder, Stream contentStream, string? contentType, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(originalName))
            throw new ArgumentException("File name required", nameof(originalName));

        await indexSnapshots.EnsureLocalIndexAsync(user, ct);

        if (user.Plan.Equals("free", StringComparison.OrdinalIgnoreCase))
        {
            var currentCount = await repository.CountAsync(user.Id, ct);
            if (currentCount >= 20)
                throw new InvalidOperationException("Free plan limit reached (20 files). Upgrade to Plus for unlimited storage.");
        }

        var (storedName, normalizedFolder, fullPath) = storage.PreparePath(user.Id, originalName, folder);

        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        await using (var fs = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            await contentStream.CopyToAsync(fs, ct);
        }

        var info = new FileInfo(fullPath);
        if (info.Length == 0)
        {
            SafeDelete(fullPath);
            throw new InvalidOperationException("Загруженный файл пустой");
        }

        if (info.Length > MaxUploadBytes)
        {
            SafeDelete(fullPath);
            throw new InvalidOperationException("File exceeds 25 MB limit");
        }

        var driveFileId = await UploadToDriveAsync(user, fullPath, originalName, contentType, ct);
        var rawExtractedText = await ExtractFullTextAsync(fullPath, ct);
        var searchableText = Sanitize(rawExtractedText);

        if (string.IsNullOrWhiteSpace(searchableText))
        {
            if (!string.IsNullOrWhiteSpace(driveFileId))
            {
                await driveStorage.DeleteBlobAsync(user, driveFileId, ct);
            }

            SafeDelete(fullPath);
            throw new InvalidOperationException("Не удалось извлечь текст из файла. Файл не сохранён.");
        }

        var item = new FileItem
        {
            UserId = user.Id,
            OriginalName = originalName,
            StoredName = storedName,
            Folder = normalizedFolder,
            ContentType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType!,
            SizeBytes = info.Length,
            UploadedAtUtc = DateTime.UtcNow,
            DriveFileId = driveFileId
        };

        var id = await repository.InsertAsync(item, ct);
        var created = item with { Id = id };
        index.Index(created, searchableText);
        await indexSnapshots.UploadSnapshotAsync(user, ct);
        await LogFileEventAsync(new FileEventEntry
        {
            UserId = user.Id,
            FileId = created.Id,
            Action = "upload",
            FileName = created.OriginalName,
            Folder = created.Folder,
            SizeBytes = created.SizeBytes,
            OccurredAtUtc = DateTime.UtcNow
        }, ct);

        SafeDelete(fullPath);

        return created;
    }

    public Task<List<FileItem>> ListAsync(int userId, CancellationToken ct) =>
        repository.ListAsync(userId, ct);

    public async Task<List<FileSearchHit>> SearchAsync(int userId, string query, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(query))
            return new List<FileSearchHit>();

        var hits = index.Search(userId, query, 25);
        if (hits.Count == 0)
            return new List<FileSearchHit>();

        var files = await repository.GetByIdsAsync(userId, hits.Select(h => h.FileId), ct);
        var map = files.ToDictionary(f => f.Id);
        var ordered = new List<FileSearchHit>();
        foreach (var hit in hits)
        {
            if (map.TryGetValue(hit.FileId, out var file))
            {
                ordered.Add(new FileSearchHit(file, hit.Score, hit.Snippet));
            }
        }
        return ordered;
    }

    public Task<FileItem?> GetAsync(long id, int userId, CancellationToken ct) =>
        repository.GetAsync(id, userId, ct);

    public async Task<bool> DeleteAsync(long id, UsersRepository.UserRow user, CancellationToken ct)
    {
        await indexSnapshots.EnsureLocalIndexAsync(user, ct);
        var file = await repository.GetAsync(id, user.Id, ct);
        if (file is null) return false;

        if (!string.IsNullOrWhiteSpace(file.DriveFileId))
        {
            await driveStorage.DeleteBlobAsync(user, file.DriveFileId, ct);
        }

        var affected = await repository.DeleteAsync(id, user.Id, ct);
        if (affected > 0)
        {
            index.Delete(user.Id, id);
            await indexSnapshots.UploadSnapshotAsync(user, ct);
            await LogFileEventAsync(new FileEventEntry
            {
                UserId = user.Id,
                FileId = file.Id,
                Action = "delete",
                FileName = file.OriginalName,
                Folder = file.Folder,
                SizeBytes = file.SizeBytes,
                OccurredAtUtc = DateTime.UtcNow
            }, ct);
            return true;
        }
        return false;
    }

    private async Task<string> ExtractFullTextAsync(string fullPath, CancellationToken ct)
    {
        var extractor = extractorFactory.GetExtractor(fullPath);
        var text = await extractor.ExtractAsync(fullPath, ct);
        return text ?? string.Empty;
    }
    private static string Sanitize(string text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        Span<char> buffer = stackalloc char[text.Length];
        var idx = 0;
        foreach (var ch in text)
        {
            if (ch == '\0')
            {
                continue;
            }
            buffer[idx++] = ch;
        }
        return new string(buffer[..idx]);
    }
    private async Task<string> UploadToDriveAsync(UsersRepository.UserRow user, string fullPath, string originalName, string? contentType, CancellationToken ct)
    {
        await using var driveStream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return await driveStorage.UploadBlobAsync(user, driveStream, originalName, contentType ?? "application/octet-stream", ct);
    }

    private async Task LogFileEventAsync(FileEventEntry entry, CancellationToken ct)
    {
        try
        {
            await fileEvents.InsertAsync(entry, ct);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[FileService] Failed to write file event '{entry.Action}' for user {entry.UserId}: {ex}");
        }
    }

    private static void SafeDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // ignore cache cleanup
        }
    }
}






