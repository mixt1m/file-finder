using System.Text;
using NPOI.SS.UserModel;
using NPOI.XSSF.UserModel;

namespace FileFinderHttpServer.Services.TextExtraction;

public sealed class XlsxExtractor : ITextExtractor
{
    private static readonly string[] Extensions = { ".xlsx" };

    public bool CanHandle(string extension) => Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase);

    public Task<string> ExtractAsync(string filePath, CancellationToken ct)
    {
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var workbook = new XSSFWorkbook(stream);
        var sb = new StringBuilder();

        for (int i = 0; i < workbook.NumberOfSheets; i++)
        {
            var sheet = workbook.GetSheetAt(i);
            foreach (IRow row in sheet)
            {
                var cells = row.Cells.Select(c => c.ToString());
                sb.AppendLine(string.Join('\t', cells));
            }
        }

        return Task.FromResult(sb.ToString());
    }
}
