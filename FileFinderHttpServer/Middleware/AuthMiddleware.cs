using FileFinderHttpServer.Core;

namespace FileFinderHttpServer.Middleware;

public sealed class AuthMiddleware : BaseMiddleware
{
    protected override Task InvokeCoreAsync(HttpContextEx ctx, Func<Task> next, CancellationToken ct)
    {
        return next();
    }
}

