using FileFinderHttpServer.Core;
using FileFinderHttpServer.Helpers;

namespace FileFinderHttpServer.Middleware;

public class ErrorHandlingMiddleware : BaseMiddleware
{
    protected override async Task InvokeCoreAsync(HttpContextEx ctx, Func<Task> next, CancellationToken ct)
    {
        try
        {
            await next();
        }
        catch (ValidationException vex)
        {
            await ctx.Response.WriteJsonAsync(new { error = "ValidationFailed", details = vex.Errors }, 400);
        }
        catch (UnauthorizedAccessException)
        {
            await ctx.Response.WriteJsonAsync(new { error = "Unauthorized" }, 401);
        }
        catch (Exception ex)
        {
            await ctx.Response.WriteJsonAsync(new { error = "InternalServerError", trace = ex.Message }, 500);
            Console.WriteLine(ex.ToString());
        }
    }
}

public sealed class ValidationException(IEnumerable<string> errors) : Exception("Validation failed")
{
    public IEnumerable<string> Errors { get; } = errors;
}

