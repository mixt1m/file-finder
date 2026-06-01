using FileFinderHttpServer.Repositories;
using FileFinderHttpServer.Services.Storage;

namespace FileFinderHttpServer.Core;

public sealed class DriveFileResult(
    DriveStorageService storage,
    UsersRepository.UserRow user,
    FileFinderHttpServer.Models.FileItem file) : IActionResult
{
    public async Task ExecuteAsync(HttpContextEx ctx, CancellationToken ct)
    {
        ctx.Response.StatusCode = 200;
        ctx.Response.ContentType = file.ContentType;
        if (!string.IsNullOrWhiteSpace(file.OriginalName))
        {
            var safe = file.OriginalName.Replace("\"", "");
            ctx.Response.AddHeader("Content-Disposition", $"attachment; filename=\"{safe}\"");
        }

        await storage.DownloadBlobAsync(user, file.DriveFileId, ctx.Response.OutputStream, ct);
    }
}
