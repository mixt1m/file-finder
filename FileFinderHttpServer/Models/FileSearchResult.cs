namespace FileFinderHttpServer.Models;

public sealed record FileSearchResult(long FileId, float Score, string? Snippet);
