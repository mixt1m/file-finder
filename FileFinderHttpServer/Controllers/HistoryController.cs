using FileFinderHttpServer.Core;
using FileFinderHttpServer.Repositories;

namespace FileFinderHttpServer.Controllers;

[Authorize]
public sealed class HistoryController(
    SearchHistoryRepository searchHistoryRepository,
    FileEventsRepository fileEventsRepository) : BaseController
{
    [HttpGet("/history/search")]
    public async Task<IActionResult> GetSearchHistory(int limit = 50, CancellationToken ct = default)
    {
        var user = HttpContext.AuthUser!;
        var safeLimit = Math.Clamp(limit, 10, 200);
        var entries = await searchHistoryRepository.ListAsync(user.Id, safeLimit, ct);
        var payload = entries.Select(e => new
        {
            e.Query,
            QueryShort = e.Query.Length > 30 ? $"{e.Query[..30]}…" : e.Query,
            e.ResultCount,
            e.ExecutedAtUtc
        });
        return Ok(payload);
    }

    [HttpGet("/history/files")]
    public async Task<IActionResult> GetFileHistory(int limit = 50, CancellationToken ct = default)
    {
        var user = HttpContext.AuthUser!;
        var safeLimit = Math.Clamp(limit, 10, 200);
        var entries = await fileEventsRepository.ListAsync(user.Id, safeLimit, ct);
        var payload = entries.Select(e => new
        {
            e.Action,
            e.FileId,
            e.FileName,
            Folder = NormalizeFolder(e.Folder, user.Id),
            e.SizeBytes,
            e.OccurredAtUtc
        });

        return Ok(payload);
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
