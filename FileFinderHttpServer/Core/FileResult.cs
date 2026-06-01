namespace FileFinderHttpServer.Core;

public sealed class FileResult(Stream stream, string contentType, string? fileName = null) : IActionResult
{
    public async Task ExecuteAsync(HttpContextEx ctx, CancellationToken ct)
    {
        await using (stream)
        {
            ctx.Response.StatusCode = 200;
            ctx.Response.ContentType = contentType;
            if (!string.IsNullOrWhiteSpace(fileName))
            {
                var safeName = fileName!.Replace("\"", "");
                ctx.Response.AddHeader("Content-Disposition", $"attachment; filename=\"{safeName}\"");
            }

            await stream.CopyToAsync(ctx.Response.OutputStream, ct);
        }
    }
}
