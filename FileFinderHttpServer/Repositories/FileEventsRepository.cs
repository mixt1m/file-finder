using FileFinderHttpServer.Models;
using Npgsql;

namespace FileFinderHttpServer.Repositories;

public sealed class FileEventsRepository
{
    private readonly NpgsqlDataSource _ds;

    public FileEventsRepository(NpgsqlDataSource ds)
    {
        _ds = ds;
    }

    public async Task InsertAsync(FileEventEntry entry, CancellationToken ct)
    {
        const string sql = """
            insert into file_events (userid, fileid, action, filename, folder, sizebytes, occurredatutc)
            values (@userId, @fileId, @action, @fileName, @folder, @size, @occurredAt);
            """;

        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("userId", entry.UserId);
        cmd.Parameters.AddWithValue("fileId", entry.FileId.HasValue ? entry.FileId.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("action", entry.Action);
        cmd.Parameters.AddWithValue("fileName", entry.FileName);
        cmd.Parameters.AddWithValue("folder", entry.Folder);
        cmd.Parameters.AddWithValue("size", entry.SizeBytes.HasValue ? entry.SizeBytes.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("occurredAt", entry.OccurredAtUtc);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<IReadOnlyList<FileEventEntry>> ListAsync(int userId, int limit, CancellationToken ct)
    {
        const string sql = """
            select id, userid, fileid, action, filename, folder, sizebytes, occurredatutc
            from file_events
            where userid = @userId
            order by occurredatutc desc
            limit @limit;
            """;

        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("userId", userId);
        cmd.Parameters.AddWithValue("limit", limit);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var result = new List<FileEventEntry>();
        while (await reader.ReadAsync(ct))
        {
            result.Add(new FileEventEntry
            {
                Id = reader.GetInt64(0),
                UserId = reader.GetInt32(1),
                FileId = reader.IsDBNull(2) ? null : reader.GetInt64(2),
                Action = reader.GetString(3),
                FileName = reader.GetString(4),
                Folder = reader.GetString(5),
                SizeBytes = reader.IsDBNull(6) ? null : reader.GetInt64(6),
                OccurredAtUtc = reader.GetDateTime(7)
            });
        }

        return result;
    }
}
