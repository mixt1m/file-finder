namespace FileFinderHttpServer.Options;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public string FromAddress { get; init; } = "";
    public string FromName { get; init; } = "FileFinder";
    public string Host { get; init; } = "";
    public int Port { get; init; } = 587;
    public bool UseSsl { get; init; }
    public string? Username { get; init; }
    public string? Password { get; init; }
}

