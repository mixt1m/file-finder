using FileFinderHttpServer.Repositories;

namespace FileFinderHttpServer.Services;

public sealed class AuthService(UsersRepository users)
{
    public async Task<string> CreateSessionForUserAsync(int userId, CancellationToken ct)
    {
        var sid = GenerateSid();
        await users.SetSessionAsync(userId, sid, ct);
        return sid;
    }

    public Task ClearSessionAsync(string sessionId, CancellationToken ct) => users.ClearSessionAsync(sessionId, ct);

    private static string GenerateSid()
    {
        var bytes = System.Security.Cryptography.RandomNumberGenerator.GetBytes(16);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}

