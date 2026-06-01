namespace FileFinderHttpServer.Services.TextExtraction;

public sealed class ExtractorFactory
{
    private readonly List<ITextExtractor> _extractors;

    public ExtractorFactory()
    {
        _extractors = new List<ITextExtractor>
        {
            new DocxExtractor(),
            new PdfExtractor(),
            new XlsExtractor(),
            new XlsxExtractor(),
            new OcrExtractor(),
            new PlainTextExtractor()
        };
    }

    public ITextExtractor GetExtractor(string filePath)
    {
        var ext = Path.GetExtension(filePath)?.ToLowerInvariant() ?? string.Empty;
        return _extractors.FirstOrDefault(x => x.CanHandle(ext)) ?? _extractors.Last();
    }
}
