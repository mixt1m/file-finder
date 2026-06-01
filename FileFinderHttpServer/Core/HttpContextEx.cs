using System.Net;

namespace FileFinderHttpServer.Core;

public sealed class HttpContextEx
{
    public HttpContextEx(HttpListenerContext raw, IServiceProvider sp, CancellationTokenSource token)
    {
        Raw = raw;
        Services = sp;
        Raw.Response.OutputStream.BeginWrite([], 0, 0, _ =>
        {
            if (!Raw.Response.OutputStream.CanWrite)
                token.Cancel();
        }, null);
        RequestAborted = token.Token;
    }

    public HttpListenerContext Raw { get; }
    public IServiceProvider Services { get; }
    public HttpListenerRequest Request => Raw.Request;
    public HttpListenerResponse Response => Raw.Response;

    public bool IsAuthenticated { get; set; }
    public SessionUser? AuthUser { get; set; }

    public object? BoundModel { get; set; }
    public Dictionary<string, object> Items { get; } = new();

    public RouteEntry? Route { get; set; }
    public Dictionary<string, string>? RouteValues { get; set; }

    public CancellationToken RequestAborted { get; }
}

public sealed class SessionUser
{
    public int Id { get; init; }
    public string FullName { get; init; } = "";
    public string? Email { get; init; }
    public string Plan { get; init; } = "free";
    public string Role { get; init; } = "User";
    public bool HasGoogleAccount { get; init; }
}
