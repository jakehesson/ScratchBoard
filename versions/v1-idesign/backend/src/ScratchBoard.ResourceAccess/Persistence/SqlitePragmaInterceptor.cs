using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using ScratchBoard.Resources;

namespace ScratchBoard.ResourceAccess.Persistence;

internal sealed class SqlitePragmaInterceptor(DatabaseOptions options) : DbConnectionInterceptor
{
    private readonly string _pragmaSql =
        SqlitePragmaSettings.BuildConnectionPragmasSql(options.EnableWal, options.BusyTimeoutMs);

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using var command = connection.CreateCommand();
        command.CommandText = _pragmaSql;
        command.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = _pragmaSql;
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }
}
