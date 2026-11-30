using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace PoC1.SqliteEfCore;

/// <summary>
/// 每次物理连接打开时配置 SQLite WAL、busy_timeout 与外键检查。
/// </summary>
public sealed class SqlitePragmaInterceptor : DbConnectionInterceptor
{
    private readonly int _busyTimeoutMs;

    public SqlitePragmaInterceptor(int busyTimeoutMs = 5000)
    {
        _busyTimeoutMs = busyTimeoutMs;
    }

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"""
            PRAGMA journal_mode = WAL;
            PRAGMA synchronous = NORMAL;
            PRAGMA busy_timeout = {_busyTimeoutMs};
            PRAGMA foreign_keys = ON;
            """;
        cmd.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = $"""
            PRAGMA journal_mode = WAL;
            PRAGMA synchronous = NORMAL;
            PRAGMA busy_timeout = {_busyTimeoutMs};
            PRAGMA foreign_keys = ON;
            """;
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }
}

/// <summary>
/// 应用层单写者写入协调器：配合 SQLite WAL + busy_timeout 避免高频并发写争用 SQLITE_BUSY。
/// </summary>
public sealed class SqliteWriteCoordinator
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<T> RunAsync<T>(Func<Task<T>> action, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            return await action();
        }
        finally
        {
            _gate.Release();
        }
    }
}
