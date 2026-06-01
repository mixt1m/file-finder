using FileFinderHttpServer.Core;
using FileFinderHttpServer.Helpers;

namespace FileFinderHttpServer.Middleware;

public sealed class ExecutionMiddleware(IServiceProvider sp) : BaseMiddleware
{ 
    protected override async Task InvokeCoreAsync(HttpContextEx ctx, Func<Task> next, CancellationToken ct)
    {
        var entry = ctx.Route;
        if (entry is null)
        {
            await next();
            return;
        }

        if (!IsAuthorized(entry.Auth, ctx))
        {
            throw new UnauthorizedAccessException();
        }

        var controller = sp.GetService(entry.ControllerType)
                         ?? ((ServiceProvider)sp).GetRequiredService(entry.ControllerType);

        if (controller is BaseController bc)
            bc.HttpContext = ctx;

        var args = new List<object?>();

        var queryMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        {
            var q = ctx.Request.Url?.Query;
            if (!string.IsNullOrEmpty(q))
            {
                foreach (var part in q!.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
                {
                    var kv = part.Split('=', 2);
                    var key = Uri.UnescapeDataString(kv[0]);
                    var val = kv.Length > 1 ? Uri.UnescapeDataString(kv[1]) : string.Empty;
                    queryMap[key] = val;
                }
            }
        }
        static object? GetDefault(Type t)
            => t.IsValueType ? Activator.CreateInstance(t) : null;
        foreach (var p in entry.Action.GetParameters())
        {
            if (entry.ModelParam != null && p == entry.ModelParam)
            {
                args.Add(ctx.BoundModel);
            }
            else if (p.ParameterType == typeof(HttpContextEx))
            {
                args.Add(ctx);
            }
            else if (p.ParameterType == typeof(CancellationToken))
            {
                args.Add(ct);
            }
            else if (ctx.RouteValues?.TryGetValue(p.Name!, out var raw) == true)
            {
                args.Add(ConvertSimple(raw, p.ParameterType));
            }
            else if (p.ParameterType == typeof(string) || p.ParameterType.IsPrimitive || p.ParameterType.IsEnum || p.ParameterType == typeof(Guid) || p.ParameterType == typeof(int) || p.ParameterType == typeof(long) || p.ParameterType == typeof(bool))
            {
                if (queryMap.TryGetValue(p.Name!, out var qv))
                {
                    args.Add(ConvertSimple(qv, p.ParameterType));
                }
                else
                {
                    args.Add(p.HasDefaultValue ? p.DefaultValue : GetDefault(p.ParameterType));
                }
            }
            else
            {
                args.Add(p.HasDefaultValue ? p.DefaultValue : GetDefault(p.ParameterType));
            }
        }

        var result = entry.Action.Invoke(controller, args.ToArray());

        if (result is Task<IActionResult> taskActionResult)
        {
            var actionResult = await taskActionResult.ConfigureAwait(false);
            await actionResult.ExecuteAsync(ctx, ct);
        }
        else if (result is IActionResult actionResult)
        {
            await actionResult.ExecuteAsync(ctx, ct);
        }
        else if (result is Task task)
        {
            await task.ConfigureAwait(false);
            var type = task.GetType();
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>))
            {
                var val = type.GetProperty("Result")?.GetValue(task);
                if (val is not null)
                    await ctx.Response.WriteJsonAsync(val, ct: ct);
            }
        }
        else if (result is not null)
        {
            await ctx.Response.WriteJsonAsync(result, ct: ct);
        }
        else
        {
            ctx.Response.StatusCode = 204;
        }
    }

    private static bool IsAuthorized(AuthorizeAttribute? auth, HttpContextEx ctx)
    {
        if (auth is null || auth.AllowAnonymous || !auth.Required.HasFlag(AuthKind.Session))
            return true;
        return ctx.AuthUser is not null && (auth.Role is null || string.Equals(ctx.AuthUser.Role, auth.Role, StringComparison.OrdinalIgnoreCase));
    }

    private static object? ConvertSimple(string value, Type type)
    {
        if (type == typeof(string)) return value;
        if (type == typeof(int) && int.TryParse(value, out var i)) return i;
        if (type == typeof(long) && long.TryParse(value, out var l)) return l;
        if (type == typeof(Guid) && Guid.TryParse(value, out var g)) return g;
        if (type == typeof(bool) && bool.TryParse(value, out var b)) return b;
        return Convert.ChangeType(value, type);
    }
}
