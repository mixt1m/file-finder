namespace FileFinderHttpServer.Core;

public abstract class BaseMiddleware : IMiddleware
{
    public async Task InvokeAsync(HttpContextEx ctx, Func<Task> next)
    {
        if (ctx.RequestAborted.IsCancellationRequested)
            return;
        try
        {
            await InvokeCoreAsync(ctx, next, ctx.RequestAborted);
        }
        catch (OperationCanceledException)
        {
            // ignore
        }
    }

    protected abstract Task InvokeCoreAsync(HttpContextEx ctx, Func<Task> next, CancellationToken ct);
}

