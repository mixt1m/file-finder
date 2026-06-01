using FileFinderHttpServer.Core;
using FileFinderHttpServer.Repositories;
using FileFinderHttpServer.Services;
using FileFinderHttpServer.Services.Indexing;
using FileFinderHttpServer.Services.Storage;
using FileFinderHttpServer.Models;
using System.Linq;
using System.IO;
using System.Net;

namespace FileFinderHttpServer.Controllers;

[Authorize]
public sealed class FilesController(
    FileService files,
    UsersRepository users,
    DriveStorageService driveStorage,
    UserIndexSnapshotService indexSnapshots,
    SearchHistoryRepository searchHistory,
    FileEventsRepository fileEvents,
    EmailService emailService) : BaseController
{
    [HttpGet("/files")]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var user = HttpContext.AuthUser!;
        var items = await files.ListAsync(user.Id, ct);
        var dto = items.Select(item => ToDto(item, user.Id)).ToArray();
        return Ok(dto);
    }

    [HttpGet("/files/search")]
    public async Task<IActionResult> Search(string? q, CancellationToken ct)
    {
        var sessionUser = HttpContext.AuthUser!;
        var user = await users.GetByIdAsync(sessionUser.Id, ct) ?? throw new InvalidOperationException("User not found");
        await indexSnapshots.EnsureLocalIndexAsync(user, ct);

        var query = q?.Trim() ?? string.Empty;
        if (query.Length < 2)
            return Ok(new { query, results = Array.Empty<object>() });

        var hits = await files.SearchAsync(user.Id, query, ct);
        var payload = hits.Select(hit => new
        {
            File = ToDto(hit.File, user.Id),
            hit.Score,
            hit.Snippet
        }).ToArray();

        await searchHistory.InsertAsync(user.Id, query, payload.Length, ct);
        return Ok(new { query, results = payload });
    }

    [HttpPost("/files")]
    public async Task<IActionResult> Upload(string? name, string? folder, CancellationToken ct)
    {
        var sessionUser = HttpContext.AuthUser!;
        var user = await users.GetByIdAsync(sessionUser.Id, ct) ?? throw new InvalidOperationException("User not found");
        var request = HttpContext.Request;
        if (!request.HasEntityBody || request.ContentLength64 <= 0)
        {
            return BadRequest(message: "Файл обязателен для загрузки");
        }

        var fileName = ResolveFileName(name, request);

        if (request.ContentLength64 > 25 * 1024 * 1024)
            return BadRequest(message: "File too large (max 25 MB)");

        try
        {
            var record = await files.UploadAsync(
                user,
                fileName,
                folder,
                request.InputStream,
                request.ContentType,
                ct);

            return Created(ToDto(record, user.Id));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(message: ex.Message);
        }
    }

    [HttpGet("/files/{id}")]
    public async Task<IActionResult> Details(long id, CancellationToken ct)
    {
        var user = HttpContext.AuthUser!;
        var record = await files.GetAsync(id, user.Id, ct);
        if (record is null) return NotFound();
        return Ok(ToDto(record, user.Id));
    }

    [HttpGet("/files/{id}/download")]
    public async Task<IActionResult> Download(long id, CancellationToken ct)
    {
        var sessionUser = HttpContext.AuthUser!;
        var user = await users.GetByIdAsync(sessionUser.Id, ct) ?? throw new InvalidOperationException("User not found");
        var record = await files.GetAsync(id, user.Id, ct);
        if (record is null) return NotFound();
        if (string.IsNullOrWhiteSpace(record.DriveFileId))
            return Problem("Drive file is missing", 500);
        return new DriveFileResult(driveStorage, user, record);
    }

    [HttpDelete("/files/{id}")]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        var sessionUser = HttpContext.AuthUser!;
        var user = await users.GetByIdAsync(sessionUser.Id, ct) ?? throw new InvalidOperationException("User not found");
        var ok = await files.DeleteAsync(id, user, ct);
        if (!ok) return NotFound();
        return NoContent();
    }

    [HttpPost("/files/{id}/send-email")]
    public async Task<IActionResult> SendToEmail(long id, CancellationToken ct)
    {
        var sessionUser = HttpContext.AuthUser!;
        var user = await users.GetByIdAsync(sessionUser.Id, ct) ?? throw new InvalidOperationException("User not found");
        if (string.IsNullOrWhiteSpace(user.Email))
            return BadRequest(message: "Укажите email в профиле, чтобы отправлять файлы.");

        var record = await files.GetAsync(id, user.Id, ct);
        if (record is null) return NotFound();
        if (string.IsNullOrWhiteSpace(record.DriveFileId))
            return Problem("Drive file is missing", 500);

        await using var buffer = new MemoryStream();
        await driveStorage.DownloadBlobAsync(user, record.DriveFileId, buffer, ct);
        buffer.Position = 0;

        await emailService.SendFileAsync(
            user.Email!,
            $"FileFinder: {record.OriginalName}",
            $"Мы отправили файл \"{record.OriginalName}\" на указанный email.",
            buffer,
            record.OriginalName,
            record.ContentType,
            ct);

        await fileEvents.InsertAsync(new FileEventEntry
        {
            UserId = user.Id,
            FileId = record.Id,
            Action = "send-email",
            FileName = record.OriginalName,
            Folder = record.Folder,
            SizeBytes = record.SizeBytes,
            OccurredAtUtc = DateTime.UtcNow
        }, ct);

        return Ok(new { status = "sent" });
    }

    private static string ResolveFileName(string? requestedName, HttpListenerRequest request)
    {
        var candidate = string.IsNullOrWhiteSpace(requestedName)
            ? request.Headers["X-File-Name"]
            : requestedName?.Trim();

        if (string.IsNullOrWhiteSpace(candidate))
        {
            candidate = $"upload-{DateTime.UtcNow:yyyyMMddHHmmss}";
        }

        if (string.IsNullOrWhiteSpace(Path.GetExtension(candidate)))
        {
            var ext = GuessExtension(request.ContentType);
            candidate = string.IsNullOrWhiteSpace(ext) ? candidate : $"{candidate.TrimEnd('.')}{ext}";
        }

        return candidate;
    }

    private static string GuessExtension(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType))
            return ".bin";

        var normalized = contentType.Split(';', 2, StringSplitOptions.TrimEntries)[0].ToLowerInvariant();
        return normalized switch
        {
            "application/pdf" => ".pdf",
            "application/msword" => ".doc",
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document" => ".docx",
            "application/vnd.ms-excel" => ".xls",
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" => ".xlsx",
            "text/plain" => ".txt",
            "text/markdown" => ".md",
            "text/csv" => ".csv",
            "image/png" => ".png",
            "image/jpeg" => ".jpg",
            _ => ".bin"
        };
    }

    private static object ToDto(FileFinderHttpServer.Models.FileItem file, int userId)
    {
        return new
        {
            file.Id,
            file.OriginalName,
            file.SizeBytes,
            file.ContentType,
            Folder = NormalizeFolder(file.Folder, userId),
            file.UploadedAtUtc
        };
    }

    private static string NormalizeFolder(string folder, int userId)
    {
        if (string.IsNullOrWhiteSpace(folder))
            return string.Empty;

        var prefix = $"user-{userId}/";
        return folder.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? folder[prefix.Length..]
            : folder;
    }
}
