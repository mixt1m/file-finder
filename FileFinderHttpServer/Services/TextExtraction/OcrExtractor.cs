using System.Net.Http.Json;

namespace FileFinderHttpServer.Services.TextExtraction;

public sealed class OcrExtractor : ITextExtractor
{
    private readonly HttpClient _httpClient = new();
    private readonly Uri _endpoint;

    public OcrExtractor()
    {
        _endpoint = new Uri("http://localhost:8000/ocr");
    }

    public bool CanHandle(string extension)
    {
        return extension is ".png" or ".jpg" or ".jpeg" or ".tiff" or ".bmp";
    }

    public async Task<string> ExtractAsync(string filePath, CancellationToken ct)
    {
        var payload = new { path = filePath };
        using var response = await _httpClient.PostAsJsonAsync(_endpoint, payload, ct);
        response.EnsureSuccessStatusCode();
        var document = await response.Content.ReadFromJsonAsync<OcrResponse>(cancellationToken: ct);
        return document?.Text ?? string.Empty;
    }

    private sealed record OcrResponse(string Text);
}
