using FileFinderHttpServer.Models;
using Npgsql;
using NpgsqlTypes;
using System.Linq;

namespace FileFinderHttpServer.Repositories;

public sealed class FileRecordsRepository
{
    private readonly NpgsqlDataSource _ds;

    public FileRecordsRepository(NpgsqlDataSource ds)
    {
        _ds = ds;
    }

    public async Task<long> InsertAsync(FileItem item, CancellationToken ct)
    {
        const string sql = """
            insert into user_files (userid, storedname, originalname, contenttype, sizebytes, folder, uploadedatutc, drivefileid)
            values (@userId, @stored, @original, @contentType, @size, @folder, @uploaded, @driveId)
            returning id;
            """;

        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("userId", item.UserId);
        cmd.Parameters.AddWithValue("stored", item.StoredName);
        cmd.Parameters.AddWithValue("original", item.OriginalName);
        cmd.Parameters.AddWithValue("contentType", item.ContentType);
        cmd.Parameters.AddWithValue("size", item.SizeBytes);
        cmd.Parameters.AddWithValue("folder", item.Folder);
        cmd.Parameters.AddWithValue("uploaded", item.UploadedAtUtc);
        cmd.Parameters.AddWithValue("driveId", item.DriveFileId);
        var id = await cmd.ExecuteScalarAsync(ct);
        return (long)id!;
    }

    public async Task<FileItem?> GetAsync(long id, int userId, CancellationToken ct)
    {
        const string sql = """
            select id, userid, storedname, originalname, contenttype, sizebytes, folder, uploadedatutc, drivefileid
            from user_files
            where id=@id and userid=@userId
            """;
        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("userId", userId);
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        if (await rd.ReadAsync(ct))
            return Map(rd);
        return null;
    }

    public async Task<List<FileItem>> ListAsync(int userId, CancellationToken ct)
    {
        const string sql = """
            select id, userid, storedname, originalname, contenttype, sizebytes, folder, uploadedatutc, drivefileid
            from user_files
            where userid=@userId
            order by uploadedatutc desc
            limit 200
            """;
        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("userId", userId);
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        var list = new List<FileItem>();
        while (await rd.ReadAsync(ct))
            list.Add(Map(rd));
        return list;
    }

    public async Task<List<FileItem>> GetByIdsAsync(int userId, IEnumerable<long> ids, CancellationToken ct)
    {
        var idArray = ids.Distinct().ToArray();
        if (idArray.Length == 0) return new List<FileItem>();

        const string sql = """
            select id, userid, storedname, originalname, contenttype, sizebytes, folder, uploadedatutc, drivefileid
            from user_files
            where userid=@userId and id = any (@ids)
            """;
        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("userId", userId);
        cmd.Parameters.AddWithValue("ids", NpgsqlDbType.Array | NpgsqlDbType.Bigint, idArray);
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        var list = new List<FileItem>();
        while (await rd.ReadAsync(ct))
            list.Add(Map(rd));
        return list;
    }

    public async Task<List<FileItem>> GetAllAsync(CancellationToken ct)
    {
        const string sql = """
            select id, userid, storedname, originalname, contenttype, sizebytes, folder, uploadedatutc, drivefileid
            from user_files
        """;
        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, conn);
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        var list = new List<FileItem>();
        while (await rd.ReadAsync(ct))
            list.Add(Map(rd));
        return list;
    }

    public async Task<int> CountAsync(int userId, CancellationToken ct)
    {
        await using var conn = await _ds.OpenConnectionAsync(ct);
        const string sql = "select count(*) from user_files where userid=@uid";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("uid", userId);
        var result = await cmd.ExecuteScalarAsync(ct);
        return Convert.ToInt32(result);
    }

    public async Task<List<FileItem>> SearchAsync(int userId, string query, CancellationToken ct)
    {
        const string sql = """
            select id, userid, storedname, originalname, contenttype, sizebytes, folder, uploadedatutc, drivefileid
            from user_files
            where userid=@userId
              and (
                 lower(originalname) like lower(@pattern)
              )
            order by uploadedatutc desc
            limit 50
            """;
        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("userId", userId);
        cmd.Parameters.AddWithValue("pattern", $"%{query}%");
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        var list = new List<FileItem>();
        while (await rd.ReadAsync(ct))
            list.Add(Map(rd));
        return list;
    }

    public async Task<int> DeleteAsync(long id, int userId, CancellationToken ct)
    {
        const string sql = "delete from user_files where id=@id and userid=@userId";
        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("userId", userId);
        return await cmd.ExecuteNonQueryAsync(ct);
    }

    private static FileItem Map(NpgsqlDataReader rd)
    {
        return new FileItem
        {
            Id = rd.GetInt64(0),
            UserId = rd.GetInt32(1),
            StoredName = rd.GetString(2),
            OriginalName = rd.GetString(3),
            ContentType = rd.GetString(4),
            SizeBytes = rd.GetInt64(5),
            Folder = rd.GetString(6),
            UploadedAtUtc = rd.GetDateTime(7),
            DriveFileId = rd.IsDBNull(8) ? "" : rd.GetString(8)
        };
    }
}
