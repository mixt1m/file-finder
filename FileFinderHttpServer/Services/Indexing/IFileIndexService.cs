using FileFinderHttpServer.Models;

namespace FileFinderHttpServer.Services.Indexing;

public interface IFileIndexService : IDisposable
{
    void Index(FileItem item, string content);
    void Delete(int userId, long fileId);
    IReadOnlyList<FileSearchResult> Search(int userId, string query, int maxResults = 25);
}
