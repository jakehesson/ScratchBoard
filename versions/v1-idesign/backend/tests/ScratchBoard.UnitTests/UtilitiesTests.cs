using System.Text.Json;
using ScratchBoard.Utilities.Abstractions;
using ScratchBoard.Utilities.Contracts;

namespace ScratchBoard.UnitTests;

public sealed class UtilitiesTests
{
    [Fact]
    public void Result_SuccessAndFailure_EnforceInvariants()
    {
        var success = Result<int>.Success(42);
        Assert.True(success.IsSuccess);
        Assert.False(success.IsFailure);
        Assert.Null(success.Error);
        Assert.Equal(42, success.Value);

        var error = AppError.Conflict();
        var failure = Result<int>.Failure(error);
        Assert.False(failure.IsSuccess);
        Assert.True(failure.IsFailure);
        Assert.Equal(ErrorKind.Conflict, failure.Error?.Kind);
        Assert.Throws<InvalidOperationException>(() => _ = failure.Value);

        var voidSuccess = Result.Success();
        Assert.True(voidSuccess.IsSuccess);

        var voidFailure = Result.Failure(AppError.NotFound(Guid.Empty));
        Assert.True(voidFailure.IsFailure);
        Assert.Equal(ErrorKind.NotFound, voidFailure.Error?.Kind);
    }

    [Fact]
    public void SystemClock_ReturnsUtcTimestamp()
    {
        var clock = new SystemClock();
        var before = DateTimeOffset.UtcNow;
        var now = clock.UtcNow;
        var after = DateTimeOffset.UtcNow;

        Assert.Equal(TimeSpan.Zero, now.Offset);
        Assert.InRange(now, before.AddSeconds(-1), after.AddSeconds(1));
    }

    [Fact]
    public void EnumJsonConverters_SerializeSnakeCaseAndRejectUnknownValues()
    {
        var json = JsonSerializer.Serialize(new
        {
            status = ItemStatus.InProgress,
            priority = ItemPriority.High
        });

        Assert.Contains("\"status\":\"in_progress\"", json, StringComparison.Ordinal);
        Assert.Contains("\"priority\":\"high\"", json, StringComparison.Ordinal);

        Assert.Equal(ItemStatus.InProgress, JsonSerializer.Deserialize<ItemStatus>("\"in_progress\""));
        Assert.Equal(ItemPriority.Low, JsonSerializer.Deserialize<ItemPriority>("\"low\""));

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ItemStatus>("\"unknown\""));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ItemStatus>("1"));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ItemPriority>("\"urgent\""));
    }

    [Fact]
    public void Constraints_MatchSpec()
    {
        Assert.Equal(1, ScratchItemConstraints.MinTitleLength);
        Assert.Equal(120, ScratchItemConstraints.MaxTitleLength);
        Assert.Equal(2000, ScratchItemConstraints.MaxDescriptionLength);
        Assert.Equal(32, ScratchItemConstraints.MaxCategoryLength);
        Assert.Equal(10, ScratchItemConstraints.MaxTagCount);
        Assert.Equal(24, ScratchItemConstraints.MaxTagLength);
        Assert.Equal(100, ScratchItemConstraints.MaxSearchQueryLength);
        Assert.Equal(1, ScratchItemConstraints.MinVersion);
    }
}
