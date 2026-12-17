namespace ScratchBoard.Resources;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    public const string DefaultConnectionString =
        "Data Source=/app/data/scratchboard.db;Cache=Shared;Default Timeout=5;Pooling=True";

    public string ConnectionString { get; set; } = DefaultConnectionString;
    public int BusyTimeoutMs { get; set; } = 5000;
    public bool EnableWal { get; set; } = true;
}

public static class SqlitePragmaSettings
{
    public const int DefaultBusyTimeoutMs = 5000;

    public static string BuildConnectionPragmasSql(bool enableWal = true, int busyTimeoutMs = DefaultBusyTimeoutMs)
    {
        var timeout = busyTimeoutMs > 0 ? busyTimeoutMs : DefaultBusyTimeoutMs;
        var journalMode = enableWal ? "WAL" : "DELETE";
        return $"""
                PRAGMA journal_mode = {journalMode};
                PRAGMA busy_timeout = {timeout};
                PRAGMA synchronous = NORMAL;
                PRAGMA foreign_keys = ON;
                """;
    }
}
