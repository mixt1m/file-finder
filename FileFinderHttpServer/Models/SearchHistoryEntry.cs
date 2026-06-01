namespace FileFinderHttpServer.Models;

public sealed record SearchHistoryEntry
{
    public long Id { get; init; }
    public int UserId { get; init; }
    public string Query { get; init; } = string.Empty;
    public int ResultCount { get; init; }
    public DateTime ExecutedAtUtc { get; init; }
}

