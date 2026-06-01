using Npgsql;
using FileFinderHttpServer.Security;

namespace FileFinderHttpServer.Repositories;

public sealed class UsersRepository
{
    private readonly NpgsqlDataSource _ds;
    public UsersRepository(NpgsqlDataSource ds) => _ds = ds;

    private const string BaseSelect = @"
        select u.id,
               u.fullname,
               u.email,
               u.plan,
               u.sessionid,
               g.googleid,
               g.access_token,
               g.refresh_token,
               g.access_expires_at,
               g.driveindexfileid,
               g.driveindexrevision
        from users u
        left join user_google g on g.userid = u.id";

    public sealed class UserRow
    {
        public int Id { get; init; }
        public string FullName { get; init; } = "";
        public string? Email { get; init; }
        public string Plan { get; init; } = "free";
        public string? SessionId { get; init; }
        public string? GoogleId { get; init; }
        public string? GoogleAccessToken { get; init; }
        public string? GoogleRefreshToken { get; init; }
        public DateTime? GoogleAccessExpiresAt { get; init; }
        public string? DriveIndexFileId { get; init; }
        public string? DriveIndexRevision { get; init; }
    }

    private static UserRow MapUser(NpgsqlDataReader rd) => new()
    {
        Id = rd.GetInt32(0),
        FullName = rd.GetString(1),
        Email = rd.IsDBNull(2) ? null : rd.GetString(2),
        Plan = rd.GetString(3),
        SessionId = rd.IsDBNull(4) ? null : rd.GetString(4),
        GoogleId = rd.IsDBNull(5) ? null : rd.GetString(5),
        GoogleAccessToken = rd.IsDBNull(6) ? null : rd.GetString(6),
        GoogleRefreshToken = rd.IsDBNull(7) ? null : rd.GetString(7),
        GoogleAccessExpiresAt = rd.IsDBNull(8) ? null : rd.GetDateTime(8),
        DriveIndexFileId = rd.IsDBNull(9) ? null : rd.GetString(9),
        DriveIndexRevision = rd.IsDBNull(10) ? null : rd.GetString(10)
    };

    public async Task<UserRow?> GetByEmailAsync(string email, CancellationToken ct)
    {
        await using var conn = await _ds.OpenConnectionAsync(ct);
        var sql = BaseSelect + " where lower(u.email) = lower(@email)";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("email", email);
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        return await rd.ReadAsync(ct) ? MapUser(rd) : null;
    }

    public async Task<UserRow?> GetByGoogleIdAsync(string googleId, CancellationToken ct)
    {
        await using var conn = await _ds.OpenConnectionAsync(ct);
        var sql = BaseSelect + " where g.googleid = @gid";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("gid", googleId);
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        return await rd.ReadAsync(ct) ? MapUser(rd) : null;
    }

    public async Task<UserRow?> GetBySessionIdAsync(string sid, CancellationToken ct)
    {
        await using var conn = await _ds.OpenConnectionAsync(ct);
        var sql = BaseSelect + " where u.sessionid = @sid";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("sid", sid);
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        return await rd.ReadAsync(ct) ? MapUser(rd) : null;
    }

    public async Task<UserRow?> GetByIdAsync(int id, CancellationToken ct)
    {
        await using var conn = await _ds.OpenConnectionAsync(ct);
        var sql = BaseSelect + " where u.id = @id";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", id);
        await using var rd = await cmd.ExecuteReaderAsync(ct);
        return await rd.ReadAsync(ct) ? MapUser(rd) : null;
    }

    public async Task LinkGoogleAccountAsync(int userId, string googleId, string accessToken, string refreshToken, DateTime accessExpiresAt, CancellationToken ct)
    {
        await using var conn = await _ds.OpenConnectionAsync(ct);
        const string sql = @"
            insert into user_google (userid, googleid, access_token, refresh_token, access_expires_at)
            values (@id, @gid, @at, @rt, @exp)
            on conflict (userid) do update
              set googleid = excluded.googleid,
                  access_token = excluded.access_token,
                  refresh_token = excluded.refresh_token,
                  access_expires_at = excluded.access_expires_at";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", userId);
        cmd.Parameters.AddWithValue("gid", googleId);
        cmd.Parameters.AddWithValue("at", accessToken);
        cmd.Parameters.AddWithValue("rt", refreshToken);
        cmd.Parameters.AddWithValue("exp", accessExpiresAt);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task UpdateGoogleAccessTokenAsync(int userId, string accessToken, DateTime expiresAt, CancellationToken ct)
    {
        await using var conn = await _ds.OpenConnectionAsync(ct);
        const string sql = @"update user_google set access_token=@at, access_expires_at=@exp where userid=@id";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("at", accessToken);
        cmd.Parameters.AddWithValue("exp", expiresAt);
        cmd.Parameters.AddWithValue("id", userId);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task UpdatePlanAsync(int userId, string plan, CancellationToken ct)
    {
        await using var conn = await _ds.OpenConnectionAsync(ct);
        const string sql = "update users set plan=@plan where id=@id";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("plan", plan);
        cmd.Parameters.AddWithValue("id", userId);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task UpdateIndexSnapshotAsync(int userId, string fileId, string revision, CancellationToken ct)
    {
        await using var conn = await _ds.OpenConnectionAsync(ct);
        const string sql = @"
            insert into user_google (userid, driveindexfileid, driveindexrevision)
            values (@id, @fid, @rev)
            on conflict (userid) do update
              set driveindexfileid = excluded.driveindexfileid,
                  driveindexrevision = excluded.driveindexrevision";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", userId);
        cmd.Parameters.AddWithValue("fid", fileId);
        cmd.Parameters.AddWithValue("rev", revision);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task SetSessionAsync(int userId, string sessionId, CancellationToken ct)
    {
        await using var conn = await _ds.OpenConnectionAsync(ct);
        const string sql = "update users set sessionid=@sid where id=@id";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("sid", sessionId);
        cmd.Parameters.AddWithValue("id", userId);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task ClearSessionAsync(string sessionId, CancellationToken ct)
    {
        await using var conn = await _ds.OpenConnectionAsync(ct);
        const string sql = "update users set sessionid=null where sessionid=@sid";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("sid", sessionId);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<int> CreateUserAsync(string? email, string fullName, CancellationToken ct)
    {
        await using var conn = await _ds.OpenConnectionAsync(ct);
        const string sql = "insert into users(fullname, email) values(@name, @mail) returning id";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("name", fullName);
        if (string.IsNullOrWhiteSpace(email))
            cmd.Parameters.AddWithValue("mail", DBNull.Value);
        else
            cmd.Parameters.AddWithValue("mail", email);
        var res = await cmd.ExecuteScalarAsync(ct);
        return (int)res!;
    }

    public async Task UpdateEmailAsync(int userId, string? email, CancellationToken ct)
    {
        await using var conn = await _ds.OpenConnectionAsync(ct);
        const string sql = "update users set email=@mail where id=@id";
        await using var cmd = new NpgsqlCommand(sql, conn);
        if (string.IsNullOrWhiteSpace(email))
            cmd.Parameters.AddWithValue("mail", DBNull.Value);
        else
            cmd.Parameters.AddWithValue("mail", email);
        cmd.Parameters.AddWithValue("id", userId);
        await cmd.ExecuteNonQueryAsync(ct);
    }
}
