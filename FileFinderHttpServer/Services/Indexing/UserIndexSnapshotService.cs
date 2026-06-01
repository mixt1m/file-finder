using FileFinderHttpServer.Repositories;
using FileFinderHttpServer.Services.Storage;
using Microsoft.Extensions.Configuration;
using System.IO.Compression;
using System.Linq;

namespace FileFinderHttpServer.Services.Indexing;

public sealed class UserIndexSnapshotService
{
    private readonly DriveStorageService _driveStorage;
    private readonly UsersRepository _users;
    private readonly string _indexRoot;
    private readonly TimeSpan _cacheTtl = TimeSpan.FromMinutes(15);

    public UserIndexSnapshotService(DriveStorageService driveStorage, UsersRepository users, IConfiguration configuration)
    {
        _driveStorage = driveStorage;
        _users = users;
        _indexRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, configuration["Indexing:Path"] ?? "LuceneIndex"));
        Directory.CreateDirectory(_indexRoot);
    }

    public string GetUserIndexPath(int userId) => Path.Combine(_indexRoot, $"user-{userId}");

    public async Task EnsureLocalIndexAsync(UsersRepository.UserRow user, CancellationToken ct)
    {
        await CleanupExpiredCachesAsync(ct);

        var path = GetUserIndexPath(user.Id);
        Directory.CreateDirectory(path);

        if (string.IsNullOrWhiteSpace(user.DriveIndexFileId))
        {
            await TouchLastAccessAsync(path, ct);
            return;
        }

        var metaPath = Path.Combine(path, ".revision");
        var localRevision = File.Exists(metaPath) ? await File.ReadAllTextAsync(metaPath, ct) : null;
        var hasPayload = HasPayload(path);

        var needsDownload = !hasPayload ||
            string.IsNullOrWhiteSpace(localRevision) ||
            string.IsNullOrWhiteSpace(user.DriveIndexRevision) ||
            !string.Equals(localRevision, user.DriveIndexRevision, StringComparison.Ordinal);

        if (needsDownload)
        {
            var tempZip = Path.Combine(Path.GetTempPath(), $"index-{Guid.NewGuid():N}.zip");
            try
            {
                await using (var fs = new FileStream(tempZip, FileMode.Create, FileAccess.Write))
                {
                    await _driveStorage.DownloadIndexAsync(user, user.DriveIndexFileId!, fs, ct);
                }

                if (Directory.Exists(path))
                    Directory.Delete(path, true);

                ZipFile.ExtractToDirectory(tempZip, path);

                if (!string.IsNullOrWhiteSpace(user.DriveIndexRevision))
                {
                    await File.WriteAllTextAsync(metaPath, user.DriveIndexRevision!, ct);
                }
            }
            finally
            {
                if (File.Exists(tempZip))
                    File.Delete(tempZip);
            }
        }

        await TouchLastAccessAsync(path, ct);
    }

    public async Task UploadSnapshotAsync(UsersRepository.UserRow user, CancellationToken ct)
    {
        var path = GetUserIndexPath(user.Id);
        Directory.CreateDirectory(path);

        var tempZip = Path.Combine(Path.GetTempPath(), $"index-{Guid.NewGuid():N}.zip");
        try
        {
            if (File.Exists(tempZip))
                File.Delete(tempZip);

            ZipFile.CreateFromDirectory(path, tempZip);

            if (!string.IsNullOrWhiteSpace(user.DriveIndexFileId))
            {
                await _driveStorage.DeleteIndexAsync(user, user.DriveIndexFileId!, ct);
            }

            await using var fs = new FileStream(tempZip, FileMode.Open, FileAccess.Read);
            var fileId = await _driveStorage.UploadIndexAsync(user, fs, $"index-{DateTime.UtcNow:yyyyMMddHHmmss}.zip", ct);
            var revision = Guid.NewGuid().ToString("N");
            await _users.UpdateIndexSnapshotAsync(user.Id, fileId, revision, ct);

            var metaPath = Path.Combine(path, ".revision");
            await File.WriteAllTextAsync(metaPath, revision, ct);
            await TouchLastAccessAsync(path, ct);
        }
        finally
        {
            if (File.Exists(tempZip))
                File.Delete(tempZip);
        }
    }
    

    private static bool HasPayload(string path)
    {
        if (!Directory.Exists(path))
            return false;

        return Directory.EnumerateFileSystemEntries(path).Any(entry =>
        {
            var name = Path.GetFileName(entry);
            return !name.Equals(".revision", StringComparison.OrdinalIgnoreCase) &&
                   !name.Equals(".lastaccess", StringComparison.OrdinalIgnoreCase);
        });
    }

    private static async Task TouchLastAccessAsync(string path, CancellationToken ct)
    {
        Directory.CreateDirectory(path);
        var marker = Path.Combine(path, ".lastaccess");
        await File.WriteAllTextAsync(marker, DateTime.UtcNow.ToString("O"), ct);
        File.SetLastWriteTimeUtc(marker, DateTime.UtcNow);
    }

    private async Task CleanupExpiredCachesAsync(CancellationToken ct)
    {
        if (!Directory.Exists(_indexRoot))
            return;

        foreach (var dir in Directory.EnumerateDirectories(_indexRoot, "user-*"))
        {
            ct.ThrowIfCancellationRequested();
            var marker = Path.Combine(dir, ".lastaccess");
            if (!File.Exists(marker))
                continue;

            DateTime lastAccessUtc;
            try
            {
                lastAccessUtc = File.GetLastWriteTimeUtc(marker);
            }
            catch
            {
                continue;
            }

            if (DateTime.UtcNow - lastAccessUtc <= _cacheTtl)
                continue;

            try
            {
                Directory.Delete(dir, true);
            }
            catch
            {
                // ignore cleanup issues
            }
        }
    }
}
