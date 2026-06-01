namespace FileFinderHttpServer.Models;

public sealed record FileSearchHit(FileItem File, float Score, string? Snippet);
