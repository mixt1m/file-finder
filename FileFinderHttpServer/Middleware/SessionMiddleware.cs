using FileFinderHttpServer.Core;
using FileFinderHttpServer.Repositories;

namespace FileFinderHttpServer.Middleware;

public sealed class SessionMiddleware(UsersRepository usersRepo) : BaseMiddleware
{
    public static string CookieName = "sid";

    protected override async Task InvokeCoreAsync(HttpContextEx ctx, Func<Task> next, CancellationToken ct)
    {
        var sid = ctx.Request.Cookies[CookieName]?.Value;
        if (!string.IsNullOrEmpty(sid))
        {
            var user = await usersRepo.GetBySessionIdAsync(sid!, ct);
            if (user is not null)
            {
                ctx.IsAuthenticated = true;
                ctx.AuthUser = new SessionUser
                {
                    Id = user.Id,
                    FullName = user.FullName,
                    Email = user.Email,
                    Plan = user.Plan,
                    Role = "User",
                    HasGoogleAccount = !string.IsNullOrWhiteSpace(user.GoogleId)
                };
                ctx.Response.AddHeader("X-Auth", "1");
            }
        }
        await next();
    }
}
