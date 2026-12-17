using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ScratchBoard.ResourceAccess;
using ScratchBoard.ResourceAccess.Persistence;
using ScratchBoard.Utilities.Abstractions;
using ScratchBoard.Utilities.Contracts;

namespace ScratchBoard.IntegrationTests;

public sealed class ResourceAccessSqliteTests : IAsyncLifetime
{
    private readonly string _tempDir = Path.Combine(
        Path.GetTempPath(),
        "scratchboard-ra-tests",
        Guid.NewGuid().ToString("N"));

    private string DbPath => Path.Combine(_tempDir, "nested", "scratchboard.db");

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }

        return Task.CompletedTask;
    }

    private ServiceProvider BuildServices(string? overrideConnectionString = null)
    {
        var connStr = overrideConnectionString ??
                      $"Data Source={DbPath};Cache=Shared;Default Timeout=5;Pooling=True";
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = connStr
            })
            .Build();

        var services = new ServiceCollection();
        services.AddScratchBoardResourceAccess(config);
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task Bootstrap_AppliesMigrations_MatchesModel_AndEnablesWalAndBusyTimeout()
    {
        await using var sp = BuildServices();
        await using var scope = sp.CreateAsyncScope();

        var bootstrap = scope.ServiceProvider.GetRequiredService<IDatabaseBootstrap>();
        await bootstrap.InitializeAsync();

        var dbContext = scope.ServiceProvider.GetRequiredService<ScratchBoardDbContext>();
        Assert.False(dbContext.Database.HasPendingModelChanges());

        await dbContext.Database.OpenConnectionAsync();
        await using var cmd = dbContext.Database.GetDbConnection().CreateCommand();
        cmd.CommandText = "PRAGMA journal_mode; PRAGMA busy_timeout; PRAGMA foreign_keys;";
        await using var reader = await cmd.ExecuteReaderAsync();

        Assert.True(await reader.ReadAsync());
        Assert.Equal("wal", reader.GetString(0), StringComparer.OrdinalIgnoreCase);

        Assert.True(await reader.NextResultAsync());
        Assert.True(await reader.ReadAsync());
        Assert.Equal(5000, reader.GetInt32(0));

        Assert.True(await reader.NextResultAsync());
        Assert.True(await reader.ReadAsync());
        Assert.Equal(1, reader.GetInt32(0));
    }

    [Fact]
    public async Task Repository_PersistsTags_AggregatesCounts_SortsChronologically_AndDetectsConcurrencyConflict()
    {
        await using var sp = BuildServices();
        await using (var initScope = sp.CreateAsyncScope())
        {
            await initScope.ServiceProvider.GetRequiredService<IDatabaseBootstrap>().InitializeAsync();
        }

        var t0 = new DateTimeOffset(2026, 12, 16, 6, 0, 0, TimeSpan.Zero);
        var item1 = new ScratchItemDto(
            Guid.NewGuid(),
            "Alpha",
            "First item",
            ItemStatus.Open,
            ItemPriority.High,
            "Backend",
            ["sqlite", "WAL"],
            1,
            t0,
            t0,
            null);

        var item2 = new ScratchItemDto(
            Guid.NewGuid(),
            "Beta",
            "Second item",
            ItemStatus.Done,
            ItemPriority.High,
            "frontend",
            ["angular"],
            1,
            t0.AddMinutes(1),
            t0.AddMinutes(2),
            t0.AddMinutes(2));

        var item3 = new ScratchItemDto(
            Guid.NewGuid(),
            "Gamma",
            null,
            ItemStatus.InProgress,
            ItemPriority.Low,
            "Ops",
            [],
            1,
            t0.AddMinutes(2),
            t0.AddMinutes(1),
            null);

        await using (var writeScope = sp.CreateAsyncScope())
        {
            var access = writeScope.ServiceProvider.GetRequiredService<IScratchItemAccess>();
            await access.CreateAsync(item1);
            await access.CreateAsync(item2);
            await access.CreateAsync(item3);
        }

        // Filtered query still returns global counts & sorted categories.
        await using (var readScope = sp.CreateAsyncScope())
        {
            var access = readScope.ServiceProvider.GetRequiredService<IScratchItemAccess>();
            var filtered = await access.QueryAsync(new NormalizedScratchItemQuery(
                Status: ItemStatus.Open,
                Priority: null,
                Category: null,
                SearchTerm: null,
                Sort: ItemSort.UpdatedDesc));

            Assert.Single(filtered.Items);
            Assert.Equal(1, filtered.TotalCount);
            Assert.Equal(["sqlite", "WAL"], filtered.Items[0].Tags);
            Assert.Equal(3, filtered.Counts.Total);
            Assert.Equal(1, filtered.Counts.Open);
            Assert.Equal(1, filtered.Counts.InProgress);
            Assert.Equal(1, filtered.Counts.Done);
            Assert.Equal(1, filtered.Counts.HighPriorityOpen);
            Assert.Equal(["Backend", "frontend", "Ops"], filtered.Categories);

            // Verify SQL ORDER BY updated_at DESC works with ISO-8601 UTC column values.
            var allUpdatedDesc = await access.QueryAsync(new NormalizedScratchItemQuery(
                null, null, null, null, ItemSort.UpdatedDesc));
            Assert.Equal([item2.Id, item3.Id, item1.Id], allUpdatedDesc.Items.Select(x => x.Id));
        }

        // Optimistic concurrency: stale expectedVersion triggers Conflict.
        await using (var updateScope = sp.CreateAsyncScope())
        {
            var access = updateScope.ServiceProvider.GetRequiredService<IScratchItemAccess>();
            var updated = item1 with { Title = "Alpha v2", Version = 2, UpdatedAt = t0.AddMinutes(5) };
            var ok = await access.UpdateAsync(updated, expectedVersion: 1);
            Assert.True(ok.IsSuccess);

            var stale = await access.UpdateAsync(
                item1 with { Title = "Alpha stale", Version = 2, UpdatedAt = t0.AddMinutes(6) },
                expectedVersion: 1);
            Assert.True(stale.IsFailure);
            Assert.Equal(ErrorKind.Conflict, stale.Error?.Kind);
        }
    }

    [Fact]
    public async Task CheckHealthAsync_ReturnsTrueOnHealthyDb_AndFalseWhenUnreachable()
    {
        await using var sp = BuildServices();
        await using (var scope = sp.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IDatabaseBootstrap>().InitializeAsync();
            var access = scope.ServiceProvider.GetRequiredService<IScratchItemAccess>();
            Assert.True(await access.CheckHealthAsync());
        }

        var missingDirPath = Path.Combine(_tempDir, "nonexistent-folder-cannot-open", "bad.db");
        await using var badSp = BuildServices($"Data Source={missingDirPath};Mode=ReadOnly");
        await using (var badScope = badSp.CreateAsyncScope())
        {
            var badAccess = badScope.ServiceProvider.GetRequiredService<IScratchItemAccess>();
            Assert.False(await badAccess.CheckHealthAsync());
        }
    }
}
