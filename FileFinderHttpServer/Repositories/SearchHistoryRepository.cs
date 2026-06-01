using FileFinderHttpServer.Models;
using Npgsql;

namespace FileFinderHttpServer.Repositories;

public sealed class SearchHistoryRepository
{
    private readonly NpgsqlDataSource _ds;

    public SearchHistoryRepository(NpgsqlDataSource ds)
    {
        _ds = ds;
    }

    public async Task InsertAsync(int userId, string query, int resultCount, CancellationToken ct)
    {
        const string sql = """
            insert into search_history (userid, query, resultcount)
            values (@userId, @query, @count);
            """;

        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("userId", userId);
        cmd.Parameters.AddWithValue("query", query);
        cmd.Parameters.AddWithValue("count", resultCount);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<IReadOnlyList<SearchHistoryEntry>> ListAsync(int userId, int limit, CancellationToken ct)
    {
        const string sql = """
            select id, userid, query, resultcount, executedatutc
            from search_history
            where userid = @userId
            order by executedatutc desc
            limit @limit;
            """;

        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("userId", userId);
        cmd.Parameters.AddWithValue("limit", limit);
        await using var reader = await cmd.ExecuteReaderAsync(ct);

        var result = new List<SearchHistoryEntry>();
        while (await reader.ReadAsync(ct))
        {
            result.Add(new SearchHistoryEntry
            {
                Id = reader.GetInt64(0),
                UserId = reader.GetInt32(1),
                Query = reader.GetString(2),
                ResultCount = reader.GetInt32(3),
                ExecutedAtUtc = reader.GetDateTime(4)
            });
        }

        return result;
    }
}

