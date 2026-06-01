namespace FileFinderHttpServer.Core;

public sealed class RedirectResult(string location, int statusCode = 302) : IActionResult
{
    public Task ExecuteAsync(HttpContextEx ctx, CancellationToken ct)
    {
        ctx.Response.StatusCode = statusCode;
        ctx.Response.AddHeader("Location", location);
        return Task.CompletedTask;
    }
}
