namespace FileFinderHttpServer.Models;

public sealed record FileItem
{
    public long Id { get; init; }
    public int UserId { get; init; }
    public string OriginalName { get; init; } = "";
    public string StoredName { get; init; } = "";
    public string ContentType { get; init; } = "application/octet-stream";
    public long SizeBytes { get; init; }
    public string Folder { get; init; } = "";
    public DateTime UploadedAtUtc { get; init; }
    public string DriveFileId { get; init; } = "";
}
