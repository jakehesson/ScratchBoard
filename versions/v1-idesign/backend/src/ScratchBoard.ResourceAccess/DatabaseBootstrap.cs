using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ScratchBoard.ResourceAccess.Persistence;
using ScratchBoard.Resources;

namespace ScratchBoard.ResourceAccess;

internal sealed class DatabaseBootstrap(
    ScratchBoardDbContext dbContext,
    DatabaseOptions options) : IDatabaseBootstrap
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        EnsureDirectoryExists(options.ConnectionString);

        await dbContext.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);

        await dbContext.Database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var pragmaCommand = dbContext.Database.GetDbConnection().CreateCommand();
            pragmaCommand.CommandText = "PRAGMA journal_mode; PRAGMA busy_timeout;";
            await using var reader = await pragmaCommand.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);

            string? journalMode = null;
            if (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                journalMode = reader.GetString(0);
            }

            int? busyTimeout = null;
            if (await reader.NextResultAsync(cancellationToken).ConfigureAwait(false) &&
                await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                busyTimeout = reader.GetInt32(0);
            }

            if (busyTimeout != options.BusyTimeoutMs)
            {
                throw new InvalidOperationException(
                    $"Expected SQLite busy_timeout={options.BusyTimeoutMs}, but got {busyTimeout?.ToString() ?? "null"}.");
            }

            if (options.EnableWal && !IsInMemory(options.ConnectionString) &&
                !string.Equals(journalMode, "wal", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Expected SQLite journal_mode=wal, but got '{journalMode ?? "null"}'.");
            }
        }
        finally
        {
            await dbContext.Database.CloseConnectionAsync().ConfigureAwait(false);
        }
    }

    private static void EnsureDirectoryExists(string connectionString)
    {
        if (IsInMemory(connectionString))
        {
            return;
        }

        var builder = new SqliteConnectionStringBuilder(connectionString);
        var dataSource = builder.DataSource;
        if (string.IsNullOrWhiteSpace(dataSource))
        {
            return;
        }

        var directory = Path.GetDirectoryName(Path.GetFullPath(dataSource));
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }

    private static bool IsInMemory(string connectionString)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        return builder.Mode == SqliteOpenMode.Memory ||
               string.Equals(builder.DataSource, ":memory:", StringComparison.OrdinalIgnoreCase);
    }
}
