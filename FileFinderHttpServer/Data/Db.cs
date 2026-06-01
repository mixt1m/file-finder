using Npgsql;

namespace FileFinderHttpServer.Data;

public static class Db
{
    public static async Task<T?> ScalarAsync<T>(this NpgsqlDataSource ds, string sql, Action<NpgsqlCommand>? bind = null, CancellationToken ct = default)
    {
        await using var conn = await ds.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, conn);
        bind?.Invoke(cmd);
        var result = await cmd.ExecuteScalarAsync(ct);
        if (result is null || result is DBNull) return default;
        return (T)Convert.ChangeType(result, typeof(T));
    }

    public static async Task<int> ExecuteAsync(this NpgsqlDataSource ds, string sql, Action<NpgsqlCommand>? bind = null, CancellationToken ct = default)
    {
        await using var conn = await ds.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, conn);
        bind?.Invoke(cmd);
        return await cmd.ExecuteNonQueryAsync(ct);
    }
}

