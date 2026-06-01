using FileFinderHttpServer.Options;
using FileFinderHttpServer.Repositories;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Drive.v3;
using Google.Apis.Services;

namespace FileFinderHttpServer.Services.Google;

public sealed class GoogleDriveServiceFactory
{
    private readonly GoogleOAuthService _oauth;
    private readonly UsersRepository _users;
    private readonly GoogleOptions _options;

    public GoogleDriveServiceFactory(GoogleOAuthService oauth, UsersRepository users, GoogleOptions options)
    {
        _oauth = oauth;
        _users = users;
        _options = options;
    }

    public async Task<DriveService> CreateAsync(UsersRepository.UserRow user, CancellationToken ct)
    {
        if (user.GoogleRefreshToken is null || user.GoogleAccessToken is null)
            throw new InvalidOperationException("Google account is not linked");

        var accessToken = user.GoogleAccessToken;
        var expiresAt = user.GoogleAccessExpiresAt ?? DateTime.MinValue;

        if (expiresAt <= DateTime.UtcNow.AddMinutes(1))
        {
            var refreshed = await _oauth.RefreshAccessTokenAsync(user.GoogleRefreshToken, ct);
            accessToken = refreshed.AccessToken;
            var newExpiry = DateTime.UtcNow.AddSeconds(refreshed.ExpiresInSeconds ?? 3600);
            await _users.UpdateGoogleAccessTokenAsync(user.Id, accessToken, newExpiry, ct);
        }

        var credential = GoogleCredential.FromAccessToken(accessToken);
        return new DriveService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = _options.DriveAppName
        });
    }
}
