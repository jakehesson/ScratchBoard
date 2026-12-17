using ScratchBoard.Engines;
using ScratchBoard.Utilities.Abstractions;
using ScratchBoard.Utilities.Contracts;

namespace ScratchBoard.UnitTests;

public sealed class ScratchItemRulesEngineTests
{
    private static readonly DateTimeOffset FixedStart = new(2026, 12, 16, 6, 0, 0, TimeSpan.Zero);

    private sealed class FakeClock(DateTimeOffset initial) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = initial;
    }

    private static (ScratchItemRulesEngine Engine, FakeClock Clock) CreateSut()
    {
        var clock = new FakeClock(FixedStart);
        return (new ScratchItemRulesEngine(clock), clock);
    }

    [Fact]
    public void ValidateAndBuildNew_AppliesDefaultsTrimsAndDeduplicatesTags()
    {
        var (engine, _) = CreateSut();

        var result = engine.ValidateAndBuildNew(new CreateScratchItemRequest(
            Title: "  Implement WAL mode  ",
            Description: "   ",
            Status: null,
            Priority: null,
            Category: "  Backend  ",
            Tags: ["API", "  ", "sqlite", "api", "SQLite", "efcore"]));

        Assert.True(result.IsSuccess);
        var item = result.Value;
        Assert.Equal("Implement WAL mode", item.Title);
        Assert.Null(item.Description);
        Assert.Equal(ItemStatus.Open, item.Status);
        Assert.False(item.IsCompleted);
        Assert.Equal(ItemPriority.Medium, item.Priority);
        Assert.Equal("Backend", item.Category);
        Assert.Equal(["API", "sqlite", "efcore"], item.Tags);
        Assert.Equal(1, item.Version);
        Assert.Equal(FixedStart, item.CreatedAt);
        Assert.Equal(FixedStart, item.UpdatedAt);
        Assert.Null(item.CompletedAt);
    }

    [Fact]
    public void ValidateAndBuildNew_WhenCreatedAsDone_SetsCompletedAt()
    {
        var (engine, _) = CreateSut();

        var result = engine.ValidateAndBuildNew(new CreateScratchItemRequest(
            Title: "Already done",
            Status: ItemStatus.Done));

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.IsCompleted);
        Assert.Equal(FixedStart, result.Value.CompletedAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateAndBuildNew_RejectsEmptyTitle(string? title)
    {
        var (engine, _) = CreateSut();

        var result = engine.ValidateAndBuildNew(new CreateScratchItemRequest(Title: title));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorKind.Validation, result.Error?.Kind);
        Assert.True(result.Error?.ValidationErrors?.ContainsKey("title"));
    }

    [Fact]
    public void ValidateAndBuildNew_RejectsOverlengthFieldsAndTooManyTags()
    {
        var (engine, _) = CreateSut();

        var tooManyTags = Enumerable.Range(1, 11).Select(i => $"tag-{i}").ToArray();
        var result = engine.ValidateAndBuildNew(new CreateScratchItemRequest(
            Title: new string('a', 121),
            Description: new string('b', 2001),
            Category: new string('c', 33),
            Tags: tooManyTags));

        Assert.True(result.IsFailure);
        var errors = result.Error!.ValidationErrors!;
        Assert.True(errors.ContainsKey("title"));
        Assert.True(errors.ContainsKey("description"));
        Assert.True(errors.ContainsKey("category"));
        Assert.True(errors.ContainsKey("tags"));
    }

    [Fact]
    public void ValidateAndBuildNew_Allows11InputTagsIfDuplicatesCollapseTo10_AndRejectsTagOver24Chars()
    {
        var (engine, _) = CreateSut();

        var collapsible = new[]
        {
            "t1", "t2", "t3", "t4", "t5", "t6", "t7", "t8", "t9", "t10", "T1"
        };
        var okResult = engine.ValidateAndBuildNew(new CreateScratchItemRequest(
            Title: "Dedup",
            Tags: collapsible));

        Assert.True(okResult.IsSuccess);
        Assert.Equal(10, okResult.Value.Tags.Count);

        var badTagResult = engine.ValidateAndBuildNew(new CreateScratchItemRequest(
            Title: "Long tag",
            Tags: [new string('x', 25)]));

        Assert.True(badTagResult.IsFailure);
        Assert.True(badTagResult.Error!.ValidationErrors!.ContainsKey("tags"));
    }

    [Fact]
    public void ValidateAndApplyUpdate_EnforcesRequiredFieldsVersionConflictAndCompletedAt()
    {
        var (engine, clock) = CreateSut();
        var created = engine.ValidateAndBuildNew(new CreateScratchItemRequest("Initial")).Value;

        var missingFields = engine.ValidateAndApplyUpdate(created, new UpdateScratchItemRequest(
            Title: "Updated",
            Status: null,
            Priority: null));
        Assert.True(missingFields.IsFailure);
        Assert.Equal(ErrorKind.Validation, missingFields.Error?.Kind);

        var staleVersion = engine.ValidateAndApplyUpdate(created, new UpdateScratchItemRequest(
            Title: "Updated",
            Status: ItemStatus.InProgress,
            Priority: ItemPriority.High,
            Version: 99));
        Assert.True(staleVersion.IsFailure);
        Assert.Equal(ErrorKind.Conflict, staleVersion.Error?.Kind);

        clock.UtcNow = FixedStart.AddMinutes(5);
        var doneUpdate = engine.ValidateAndApplyUpdate(created, new UpdateScratchItemRequest(
            Title: "Completed",
            Status: ItemStatus.Done,
            Priority: ItemPriority.High,
            Version: 1));
        Assert.True(doneUpdate.IsSuccess);
        Assert.Equal(2, doneUpdate.Value.Version);
        Assert.Equal(clock.UtcNow, doneUpdate.Value.CompletedAt);

        clock.UtcNow = FixedStart.AddMinutes(10);
        var reopenUpdate = engine.ValidateAndApplyUpdate(doneUpdate.Value, new UpdateScratchItemRequest(
            Title: "Reopened",
            Status: ItemStatus.Open,
            Priority: ItemPriority.Medium,
            Version: null));
        Assert.True(reopenUpdate.IsSuccess);
        Assert.Equal(3, reopenUpdate.Value.Version);
        Assert.Null(reopenUpdate.Value.CompletedAt);
    }

    [Fact]
    public void ToggleCompletion_TransitionsOpenOrInProgressToDone_AndDoneToOpen()
    {
        var (engine, clock) = CreateSut();
        var item = engine.ValidateAndBuildNew(new CreateScratchItemRequest(
            "Task",
            Status: ItemStatus.InProgress)).Value;

        clock.UtcNow = FixedStart.AddMinutes(2);
        var doneResult = engine.ToggleCompletion(item, expectedVersion: 1);
        Assert.True(doneResult.IsSuccess);
        Assert.Equal(ItemStatus.Done, doneResult.Value.Status);
        Assert.True(doneResult.Value.IsCompleted);
        Assert.Equal(clock.UtcNow, doneResult.Value.CompletedAt);
        Assert.Equal(2, doneResult.Value.Version);

        clock.UtcNow = FixedStart.AddMinutes(4);
        var reopenResult = engine.ToggleCompletion(doneResult.Value, expectedVersion: null);
        Assert.True(reopenResult.IsSuccess);
        Assert.Equal(ItemStatus.Open, reopenResult.Value.Status);
        Assert.False(reopenResult.Value.IsCompleted);
        Assert.Null(reopenResult.Value.CompletedAt);
        Assert.Equal(3, reopenResult.Value.Version);

        var conflictResult = engine.ToggleCompletion(reopenResult.Value, expectedVersion: 2);
        Assert.True(conflictResult.IsFailure);
        Assert.Equal(ErrorKind.Conflict, conflictResult.Error?.Kind);
    }

    [Fact]
    public void TransitionStatus_HandlesDonePreservationAndConflicts()
    {
        var (engine, clock) = CreateSut();
        var item = engine.ValidateAndBuildNew(new CreateScratchItemRequest("Status test")).Value;

        clock.UtcNow = FixedStart.AddMinutes(1);
        var done1 = engine.TransitionStatus(item, new UpdateScratchItemStatusRequest(ItemStatus.Done, 1)).Value;
        Assert.Equal(clock.UtcNow, done1.CompletedAt);

        clock.UtcNow = FixedStart.AddMinutes(3);
        var done2 = engine.TransitionStatus(done1, new UpdateScratchItemStatusRequest(ItemStatus.Done, 2)).Value;
        Assert.Equal(FixedStart.AddMinutes(1), done2.CompletedAt);

        clock.UtcNow = FixedStart.AddMinutes(5);
        var inProgress = engine.TransitionStatus(done2, new UpdateScratchItemStatusRequest(ItemStatus.InProgress, 3)).Value;
        Assert.Null(inProgress.CompletedAt);
    }

    [Fact]
    public void NormalizeQuery_ValidatesAndAppliesDefaults()
    {
        var (engine, _) = CreateSut();

        var defaultQuery = engine.NormalizeQuery(new ScratchItemQuery("all", "all", "  Ops ", "  wal  ", null));
        Assert.True(defaultQuery.IsSuccess);
        Assert.Null(defaultQuery.Value.Status);
        Assert.Null(defaultQuery.Value.Priority);
        Assert.Equal("Ops", defaultQuery.Value.Category);
        Assert.Equal("wal", defaultQuery.Value.SearchTerm);
        Assert.Equal(ItemSort.UpdatedDesc, defaultQuery.Value.Sort);

        var invalid = engine.NormalizeQuery(new ScratchItemQuery(
            Status: "bogus",
            Priority: "urgent",
            Category: new string('c', 33),
            Q: new string('q', 101),
            Sort: "random"));

        Assert.True(invalid.IsFailure);
        var errors = invalid.Error!.ValidationErrors!;
        Assert.True(errors.ContainsKey("status"));
        Assert.True(errors.ContainsKey("priority"));
        Assert.True(errors.ContainsKey("category"));
        Assert.True(errors.ContainsKey("q"));
        Assert.True(errors.ContainsKey("sort"));
    }
}
