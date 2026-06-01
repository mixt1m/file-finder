using FileFinderHttpServer.Models;
using Lucene.Net.Analysis;
using Lucene.Net.Analysis.Ru;
using Lucene.Net.Documents;
using Lucene.Net.Index;
using Lucene.Net.QueryParsers.Classic;
using Lucene.Net.Search;
using Lucene.Net.Store;
using Lucene.Net.Util;
using Microsoft.Extensions.Configuration;

namespace FileFinderHttpServer.Services.Indexing;

public sealed class LuceneFileIndexService : IFileIndexService
{
    private static readonly LuceneVersion AppLuceneVersion = LuceneVersion.LUCENE_48;
    private readonly string _indexRoot;
    private readonly Analyzer _analyzer;

    public LuceneFileIndexService(IConfiguration configuration)
    {
        _indexRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, configuration["Indexing:Path"] ?? "LuceneIndex"));
        System.IO.Directory.CreateDirectory(_indexRoot);
        _analyzer = new RussianAnalyzer(AppLuceneVersion);
    }

    public void Index(FileItem item, string content)
    {
        var path = GetUserIndexPath(item.UserId);
        System.IO.Directory.CreateDirectory(path);

        using var dir = FSDirectory.Open(path);
        var config = new IndexWriterConfig(AppLuceneVersion, _analyzer);
        using var writer = new IndexWriter(dir, config);

        var doc = new Document
        {
            new StringField("id", item.Id.ToString(), Field.Store.YES),
            new StringField("userId", item.UserId.ToString(), Field.Store.YES),
            new StringField("name", item.OriginalName, Field.Store.YES),
            new TextField("content", content ?? string.Empty, Field.Store.YES),
            new StoredField("folder", item.Folder),
            new StoredField("size", item.SizeBytes)
        };

        writer.UpdateDocument(new Term("id", item.Id.ToString()), doc);
        writer.Commit();
    }

    public void Delete(int userId, long fileId)
    {
        var path = GetUserIndexPath(userId);
        if (!System.IO.Directory.Exists(path))
            return;

        using var dir = FSDirectory.Open(path);
        var config = new IndexWriterConfig(AppLuceneVersion, _analyzer);
        using var writer = new IndexWriter(dir, config);
        writer.DeleteDocuments(new Term("id", fileId.ToString()));
        writer.Commit();
    }

    public IReadOnlyList<FileSearchResult> Search(int userId, string query, int maxResults = 25)
    {
        var path = GetUserIndexPath(userId);
        if (!System.IO.Directory.Exists(path))
            return Array.Empty<FileSearchResult>();

        try
        {
            using var dir = FSDirectory.Open(path);
            if (!DirectoryReader.IndexExists(dir))
                return Array.Empty<FileSearchResult>();

            using var reader = DirectoryReader.Open(dir);
            var searcher = new IndexSearcher(reader);

            var parser = new MultiFieldQueryParser(AppLuceneVersion, new[] { "content", "name" }, _analyzer);
            Query parsedQuery;
            try
            {
                parsedQuery = parser.Parse(BuildFuzzyQuery(query));
            }
            catch
            {
                parsedQuery = parser.Parse(QueryParserBase.Escape(query));
            }

            var hits = searcher.Search(parsedQuery, maxResults).ScoreDocs;
            var results = new List<FileSearchResult>(hits.Length);
            foreach (var hit in hits)
            {
                var doc = searcher.Doc(hit.Doc);
                var snippet = doc.Get("content");
                if (!string.IsNullOrEmpty(snippet) && snippet.Length > 180)
                {
                    snippet = snippet[..180];
                }
                results.Add(new FileSearchResult(
                    FileId: long.Parse(doc.Get("id")),
                    Score: hit.Score,
                    Snippet: snippet));
            }

            return results;
        }
        catch (IndexNotFoundException)
        {
            return Array.Empty<FileSearchResult>();
        }
    }

    public void Dispose()
    {
        _analyzer?.Dispose();
    }

    private string GetUserIndexPath(int userId) => Path.Combine(_indexRoot, $"user-{userId}");

    private static string BuildFuzzyQuery(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        var words = input.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        var builder = new System.Text.StringBuilder();
        foreach (var word in words)
        {
            if (word.Length <= 2)
                builder.Append(word).Append(' ');
            else
                builder.Append(word).Append("~1 ");
        }

        return builder.ToString().Trim();
    }
}
