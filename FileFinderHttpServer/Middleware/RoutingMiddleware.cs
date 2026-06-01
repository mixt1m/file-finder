using FileFinderHttpServer.Core;
using FileFinderHttpServer.Helpers;

namespace FileFinderHttpServer.Middleware;

public sealed class RoutingMiddleware(RouteTable routes) : BaseMiddleware
{
    protected override async Task InvokeCoreAsync(HttpContextEx ctx, Func<Task> next, CancellationToken ct)
    {
        var match = routes.Match(ctx.Request.Url!.AbsolutePath, ctx.Request.HttpMethod);
        if (match is null)
        {
            await next();
            return;
        }

        var (entry, routeValues) = match.Value;
        ctx.Route = entry;

        if (entry.ModelParam is { } mp && ctx.Request.HasEntityBody)
        {
            var model = await ctx.Request.BindAsync(mp.ParameterType, token: ct);
            ctx.BoundModel = model;
        }

        ctx.RouteValues = routeValues;
        await next();
    }
}

