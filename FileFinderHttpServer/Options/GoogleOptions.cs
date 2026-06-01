namespace FileFinderHttpServer.Options;

public sealed class GoogleOptions
{
    public const string SectionName = "Google";

    public string ClientId { get; init; } = string.Empty;
    public string ClientSecret { get; init; } = string.Empty;
    public string RedirectUri { get; init; } = string.Empty;
    public string DriveAppName { get; init; } = "FileFinder";
    public int UploadChunkSizeBytes { get; init; } = 5 * 1024 * 1024;
}
