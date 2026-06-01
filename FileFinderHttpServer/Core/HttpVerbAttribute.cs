namespace FileFinderHttpServer.Core;

public abstract class HttpVerbAttribute(string method, string template) : Attribute
{
    public string Template { get; } = template;
    public string Method { get; } = method;
}
public sealed class HttpGetAttribute(string template) : HttpVerbAttribute("GET", template);
public sealed class HttpPostAttribute(string template) : HttpVerbAttribute("POST", template);
public sealed class HttpPutAttribute(string template) : HttpVerbAttribute("PUT", template);
public sealed class HttpDeleteAttribute(string template) : HttpVerbAttribute("DELETE", template);

[Flags]
public enum AuthKind { None = 0, Session = 1 }

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = true, AllowMultiple = false)]
public sealed class AuthorizeAttribute : Attribute
{
    public bool AllowAnonymous { get; init; } = false;
    public AuthKind Required { get; init; } = AuthKind.Session;
    public string? Role { get; init; }
}

