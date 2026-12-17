using ScratchBoard.Engines;
using ScratchBoard.Managers;
using ScratchBoard.ResourceAccess;
using ScratchBoard.Utilities.Abstractions;
using ScratchBoard.Utilities.Contracts;

namespace ScratchBoard.UnitTests;

public sealed class ScratchItemManagerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 6, 30, 0, TimeSpan.Zero);

    private sealed class StubClock : IClock
    {
        public DateTimeOffset UtcNow => Now;
    }

    private sealed class FakeItemAccess : IScratchItemAccess
    {
        public readonly Dictionary<Guid, ScratchItemDto> Store = new();
        public bool Healthy { get; set; } = true;
        public Result<ScratchItemDto>? OverrideUpdateResult { get; set; }
        public NormalizedScratchItemQuery? LastQuery { get; private set; }

        public Task<ScratchItemListResponse> QueryAsync(
            NormalizedScratchItemQuery query,
            CancellationToken cancellationToken = default)
        {
            LastQuery = query;
            var items = Store.Values.ToArray();
            return Task.FromResult(new ScratchItemListResponse(
                items,
                items.Length,
                new ScratchItemCountsDto(items.Length, items.Length, 0, 0, 0),
                []));
        }

        public Task<ScratchItemDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Store.GetValueOrDefault(id));

        public Task<ScratchItemDto> CreateAsync(ScratchItemDto item, CancellationToken cancellationToken = default)
        {
            Store[item.Id] = item;
            return Task.FromResult(item);
        }

        public Task<Result<ScratchItemDto>> UpdateAsync(
            ScratchItemDto item,
            int expectedVersion,
            CancellationToken cancellationToken = default)
        {
            if (OverrideUpdateResult.HasValue)
            {
                return Task.FromResult(OverrideUpdateResult.Value);
            }

            Store[item.Id] = item;
            return Task.FromResult(Result<ScratchItemDto>.Success(item));
        }

        public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Store.Remove(id));

        public Task<bool> CheckHealthAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Healthy);
    }

    private static (ScratchItemManager Manager, HealthManager Health, FakeItemAccess Access) CreateSut()
    {
        var clock = new StubClock();
        var access = new FakeItemAccess();
        var engine = new ScratchItemRulesEngine(clock);
        return (new ScratchItemManager(access, engine), new HealthManager(access, clock), access);
    }

    [Fact]
    public async Task CreateAndGetById_PersistsAndReturnsNotFoundForMissing()
    {
        var (manager, _, _) = CreateSut();

        var missing = await manager.GetByIdAsync(Guid.NewGuid());
        Assert.True(missing.IsFailure);
        Assert.Equal(ErrorKind.NotFound, missing.Error?.Kind);

        var created = await manager.CreateAsync(new CreateScratchItemRequest("Write manager tests"));
        Assert.True(created.IsSuccess);

        var fetched = await manager.GetByIdAsync(created.Value.Id);
        Assert.True(fetched.IsSuccess);
        Assert.Equal(created.Value.Id, fetched.Value.Id);
    }

    [Fact]
    public async Task UpdateAndDelete_PropagateNotFoundValidationAndConflict()
    {
        var (manager, _, access) = CreateSut();

        var missingUpdate = await manager.UpdateAsync(
            Guid.NewGuid(),
            new UpdateScratchItemRequest("X", Status: ItemStatus.Open, Priority: ItemPriority.Low));
        Assert.Equal(ErrorKind.NotFound, missingUpdate.Error?.Kind);

        var created = (await manager.CreateAsync(new CreateScratchItemRequest("Item"))).Value;

        var badUpdate = await manager.UpdateAsync(
            created.Id,
            new UpdateScratchItemRequest("", Status: ItemStatus.Open, Priority: ItemPriority.Low));
        Assert.Equal(ErrorKind.Validation, badUpdate.Error?.Kind);

        access.OverrideUpdateResult = Result<ScratchItemDto>.Failure(AppError.Conflict());
        var conflict = await manager.UpdateAsync(
            created.Id,
            new UpdateScratchItemRequest("Valid", Status: ItemStatus.InProgress, Priority: ItemPriority.High, Version: 1));
        Assert.Equal(ErrorKind.Conflict, conflict.Error?.Kind);

        access.OverrideUpdateResult = null;
        var deleted = await manager.DeleteAsync(created.Id);
        Assert.True(deleted.IsSuccess);

        var secondDelete = await manager.DeleteAsync(created.Id);
        Assert.Equal(ErrorKind.NotFound, secondDelete.Error?.Kind);
    }

    [Fact]
    public async Task ListAsync_NormalizesQueryAndRejectsInvalidFilter()
    {
        var (manager, _, access) = CreateSut();

        var invalid = await manager.ListAsync(new ScratchItemQuery(Status: "not_valid"));
        Assert.Equal(ErrorKind.Validation, invalid.Error?.Kind);

        var valid = await manager.ListAsync(new ScratchItemQuery(Status: "open", Sort: "priority_desc"));
        Assert.True(valid.IsSuccess);
        Assert.Equal(ItemStatus.Open, access.LastQuery?.Status);
        Assert.Equal(ItemSort.PriorityDesc, access.LastQuery?.Sort);
    }

    [Fact]
    public async Task HealthManager_ReflectsDatabaseHealth()
    {
        var (_, health, access) = CreateSut();

        access.Healthy = true;
        var ok = await health.CheckHealthAsync();
        Assert.Equal("Healthy", ok.Status);
        Assert.Equal("Healthy", ok.Checks["database"]);
        Assert.Equal(Now, ok.TimestampUtc);

        access.Healthy = false;
        var down = await health.CheckHealthAsync();
        Assert.Equal("Unhealthy", down.Status);
        Assert.Equal("Unhealthy", down.Checks["database"]);
    }
}
