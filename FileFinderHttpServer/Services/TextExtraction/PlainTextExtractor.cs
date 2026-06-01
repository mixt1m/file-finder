using System.Text;

namespace FileFinderHttpServer.Services.TextExtraction;

public sealed class PlainTextExtractor : ITextExtractor
{
    private static readonly HashSet<string> SupportedExtensions =
        new(StringComparer.OrdinalIgnoreCase) { ".txt", ".md", ".csv", ".log" };

    public bool CanHandle(string extension) => SupportedExtensions.Contains(extension) || string.IsNullOrWhiteSpace(extension);

    public async Task<string> ExtractAsync(string filePath, CancellationToken ct)
    {
        var encoding = DetectEncoding(filePath);
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var reader = new StreamReader(stream, encoding);
        var text = await reader.ReadToEndAsync(ct);
        return text ?? string.Empty;
    }

    private static Encoding DetectEncoding(string filePath)
    {
        using var stream = File.OpenRead(filePath);
        if (stream.Length >= 3)
        {
            Span<byte> bom = stackalloc byte[3];
            stream.ReadExactly(bom);
            stream.Position = 0;
            if (bom[0] == 0xEF && bom[1] == 0xBB && bom[2] == 0xBF)
                return Encoding.UTF8;
        }
        stream.Position = 0;
        return Encoding.UTF8;
    }
}
