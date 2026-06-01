using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Docnet.Core;
using Docnet.Core.Models;

namespace FileFinderHttpServer.Services.TextExtraction;

public sealed class PdfExtractor : ITextExtractor
{
    private static readonly string[] Extensions = { ".pdf" };
    private readonly OcrExtractor _ocr = new();

    public bool CanHandle(string extension) => Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase);

    public async Task<string> ExtractAsync(string filePath, CancellationToken ct)
    {
        try
        {
            return await Task.Run(() =>
            {
                var builder = new StringBuilder();
                var bytes = File.ReadAllBytes(filePath);
                using var library = DocLib.Instance;
                using var reader = library.GetDocReader(bytes, new PageDimensions(1080, 1920));
                var pageCount = reader.GetPageCount();
                for (var pageIndex = 0; pageIndex < pageCount; pageIndex++)
                {
                    ct.ThrowIfCancellationRequested();
                    using var pageReader = reader.GetPageReader(pageIndex);
                    var text = pageReader.GetText();
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        builder.AppendLine(text);
                    }
                }

                var content = builder.ToString();
                if (!string.IsNullOrWhiteSpace(content))
                {
                    return content;
                }

                // fallback to OCR (например, для сканов)
                try
                {
                    return _ocr.ExtractAsync(filePath, ct).GetAwaiter().GetResult();
                }
                catch (Exception ocrEx)
                {
                    Console.Error.WriteLine($"[PdfExtractor] OCR fallback failed for '{filePath}': {ocrEx}");
                    return string.Empty;
                }
            }, ct);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[PdfExtractor] Extraction failed for '{filePath}': {ex}");
            throw;
        }
    }
}
