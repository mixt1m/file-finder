using FileFinderHttpServer.Models;
using Microsoft.Extensions.Configuration;
using System.Linq;

namespace FileFinderHttpServer.Services;

public sealed class FileStorageService
{
    private readonly string _root;

    public FileStorageService(IConfiguration configuration)
    {
        var configured = configuration["Storage:Root"];
        _root = string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(AppContext.BaseDirectory, "Storage")
            : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, configured));
        Directory.CreateDirectory(_root);
    }

    public (string StoredName, string Folder, string FullPath) PreparePath(int userId, string originalName, string? customFolder)
    {
        var relativeSegment = !string.IsNullOrWhiteSpace(customFolder)
            ? SanitizeRelativePath(customFolder)
            : DateTime.UtcNow.ToString("yyyy\\MM\\dd");
        var folder = Path.Combine($"user-{userId}", relativeSegment);
        var normalizedFolder = folder.Replace('\\', '/');
        var absoluteFolder = Path.Combine(_root, folder);
        Directory.CreateDirectory(absoluteFolder);

        var ext = Path.GetExtension(originalName);
        var stored = $"{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(absoluteFolder, stored);
        return (stored, normalizedFolder, fullPath);
    }

    public string ResolveFullPath(FileItem file)
    {
        var folder = file.Folder.Replace('/', Path.DirectorySeparatorChar);
        return Path.Combine(_root, folder, file.StoredName);
    }

    private static string SanitizeRelativePath(string folder)
    {
        var parts = folder.Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(static part => string.Concat(part.Where(char.IsLetterOrDigit)));
        var path = Path.Combine(parts.ToArray());
        return string.IsNullOrWhiteSpace(path) ? "uncategorized" : path;
    }
}
