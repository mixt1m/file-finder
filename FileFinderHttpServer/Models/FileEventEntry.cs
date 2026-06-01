namespace FileFinderHttpServer.Models;

public sealed record FileEventEntry
{
    public long Id { get; init; }
    public int UserId { get; init; }
    public long? FileId { get; init; }
    public string Action { get; init; } = string.Empty;
    public string FileName { get; init; } = string.Empty;
    public string Folder { get; init; } = string.Empty;
    public long? SizeBytes { get; init; }
    public DateTime OccurredAtUtc { get; init; }
}

