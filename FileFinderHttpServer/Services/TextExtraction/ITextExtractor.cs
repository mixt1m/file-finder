namespace FileFinderHttpServer.Services.TextExtraction;

public interface ITextExtractor
{
    bool CanHandle(string extension);
    Task<string> ExtractAsync(string filePath, CancellationToken ct);
}
