using FileFinderHttpServer.Core;
using FileFinderHttpServer.Middleware;
using FileFinderHttpServer.Repositories;
using FileFinderHttpServer.Services;
using FileFinderHttpServer.Services.Google;
using FileFinderHttpServer.Services.Storage;
using Google.Apis.Auth;

namespace FileFinderHttpServer.Controllers;

public sealed class AuthController(
    AuthService auth,
    UsersRepository users,
    GoogleOAuthService googleOAuth,
    DriveStorageService driveStorage) : BaseController
{

    [HttpGet("/auth/google")]
    [Authorize(AllowAnonymous = true)]
    public IActionResult GoogleAuth(string? returnUrl = null)
    {
        var state = string.IsNullOrWhiteSpace(returnUrl) ? "/" : returnUrl;
        var url = googleOAuth.CreateAuthorizationUrl(state);
        return new RedirectResult(url);
    }

    [HttpGet("/auth/google/callback")]
    [Authorize(AllowAnonymous = true)]
    public async Task<IActionResult> GoogleCallback(string? code, string? state, string? error, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(error))
        {
            return new RedirectResult($"/?error={Uri.EscapeDataString(error)}");
        }

        if (string.IsNullOrWhiteSpace(code))
            return BadRequest("Missing OAuth code");
        var token = await googleOAuth.ExchangeCodeAsync(code, ct);
        var payload = await GoogleJsonWebSignature.ValidateAsync(token.IdToken);

        var googleId = payload.Subject;
        var email = payload.Email;
        var displayName = payload.Name ?? email ?? $"Google user {googleId}";

        var user = await users.GetByGoogleIdAsync(googleId, ct)
                   ?? (string.IsNullOrWhiteSpace(email)
                       ? null
                       : await users.GetByEmailAsync(email, ct));

        if (user is null)
        {
            var newUserId = await users.CreateUserAsync(email, displayName, ct);
            user = await users.GetByIdAsync(newUserId, ct);
        }

        if (user is null)
            return Problem("Failed to create user", 500);

        if (string.IsNullOrWhiteSpace(user.Email) && !string.IsNullOrWhiteSpace(email))
        {
            await users.UpdateEmailAsync(user.Id, email, ct);
            user = await users.GetByIdAsync(user.Id, ct);
        }

        if (user is null)
            return Problem("Unable to reload user", 500);

        var refreshToken = token.RefreshToken ?? user.GoogleRefreshToken ?? throw new InvalidOperationException("No refresh token provided by Google");

        await users.LinkGoogleAccountAsync(
            user.Id,
            googleId,
            token.AccessToken,
            refreshToken,
            DateTime.UtcNow.AddSeconds(token.ExpiresInSeconds ?? 3600),
            ct);

        user = await users.GetByIdAsync(user.Id, ct);
        if (user is null)
            return Problem("Unable to reload user", 500);

        var sessionId = await auth.CreateSessionForUserAsync(user.Id, ct);
        IssueSessionCookie(sessionId);
        await driveStorage.EnsureWorkspaceAsync(user, ct);

        return new RedirectResult(string.IsNullOrWhiteSpace(state) ? "/" : state);
    }

    [HttpGet("/me")]
    [Authorize]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var sessionUser = HttpContext.AuthUser!;
        var user = await users.GetByIdAsync(sessionUser.Id, ct);
        if (user is null)
            return Unauthorized();
        return Ok(new
        {
            id = user.Id,
            fullName = user.FullName,
            email = user.Email,
            plan = user.Plan,
            hasGoogle = !string.IsNullOrWhiteSpace(user.GoogleId)
        });
    }

    [HttpPost("/auth/logout")]
    [Authorize]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        var sid = HttpContext.Request.Cookies[SessionMiddleware.CookieName]?.Value;
        if (!string.IsNullOrWhiteSpace(sid))
        {
            await auth.ClearSessionAsync(sid, ct);
        }
        HttpContext.Response.AddHeader("Set-Cookie", $"{SessionMiddleware.CookieName}=; Path=/; HttpOnly; Max-Age=0");
        return NoContent();
    }

    private void IssueSessionCookie(string sessionId)
    {
        var cookie = new System.Net.Cookie(SessionMiddleware.CookieName, sessionId)
        {
            HttpOnly = true,
            Secure = false,
            Path = "/",
            Expires = DateTime.UtcNow.AddHours(1)
        };
        HttpContext.Response.Cookies.Add(cookie);
        const int maxAge = 3600;
        HttpContext.Response.AddHeader("Set-Cookie", $"{SessionMiddleware.CookieName}={sessionId}; Path=/; HttpOnly; Max-Age={maxAge}");
    }
}
