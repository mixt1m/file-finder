using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace FileFinderHttpServer.Services.TextExtraction;

public sealed class DocxExtractor : ITextExtractor
{
    private static readonly string[] Extensions = { ".docx" };

    public bool CanHandle(string extension) => Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase);

    public Task<string> ExtractAsync(string filePath, CancellationToken ct)
    {
        using var doc = WordprocessingDocument.Open(filePath, false);
        var body = doc.MainDocumentPart?.Document.Body;
        if (body == null) return Task.FromResult(string.Empty);

        var paragraphs = body.Elements<Paragraph>()
            .Select(p => string.Concat(p.Descendants<Text>().Select(t => t.Text)))
            .Where(text => !string.IsNullOrWhiteSpace(text));

        var result = string.Join(Environment.NewLine, paragraphs);
        return Task.FromResult(result);
    }
}
