using FileFinderHttpServer.Options;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Drive.v3;

namespace FileFinderHttpServer.Services.Google;

public sealed class GoogleOAuthService
{
    private readonly GoogleOptions _options;
    private readonly GoogleAuthorizationCodeFlow _flow;
    private static readonly string[] DriveScopes =
    [
        DriveService.Scope.DriveFile,
        DriveService.Scope.DriveAppdata,
        "openid",
        "email",
        "profile"
    ];

    public GoogleOAuthService(GoogleOptions options)
    {
        _options = options;
        _flow = new GoogleAuthorizationCodeFlow(new GoogleAuthorizationCodeFlow.Initializer
        {
            ClientSecrets = new ClientSecrets
            {
                ClientId = _options.ClientId,
                ClientSecret = _options.ClientSecret
            },
            Scopes = DriveScopes
        });
    }

    public string CreateAuthorizationUrl(string state)
    {
        var query = new QueryStringBuilder()
            .Add("client_id", _options.ClientId)
            .Add("redirect_uri", _options.RedirectUri)
            .Add("response_type", "code")
            .Add("scope", string.Join(' ', DriveScopes))
            .Add("access_type", "offline")
            .Add("include_granted_scopes", "true")
            .Add("prompt", "consent")
            .Add("state", state);

        return "https://accounts.google.com/o/oauth2/v2/auth" + query.Build();
    }

    public async Task<TokenResponse> ExchangeCodeAsync(string code, CancellationToken ct)
    {
        return await _flow.ExchangeCodeForTokenAsync(
            userId: "user",
            code,
            _options.RedirectUri,
            ct);
    }

    public async Task<TokenResponse> RefreshAccessTokenAsync(string refreshToken, CancellationToken ct)
    {
        return await _flow.RefreshTokenAsync("user", refreshToken, ct);
    }
}
