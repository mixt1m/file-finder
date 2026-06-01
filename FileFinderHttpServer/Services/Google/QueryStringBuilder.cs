namespace FileFinderHttpServer.Services.Google;

internal sealed class QueryStringBuilder
{
    private readonly List<string> _pairs = new();

    public QueryStringBuilder Add(string name, string? value)
    {
        if (value is null) return this;
        _pairs.Add($"{Escape(name)}={Escape(value)}");
        return this;
    }

    public string Build()
    {
        return _pairs.Count == 0 ? string.Empty : "?" + string.Join("&", _pairs);
    }

    private static string Escape(string value) => Uri.EscapeDataString(value);
}
