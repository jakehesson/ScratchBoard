namespace ScratchBoard.Utilities.Contracts;

public sealed record ScratchItemDto(
    Guid Id,
    string Title,
    string? Description,
    ItemStatus Status,
    ItemPriority Priority,
    string? Category,
    IReadOnlyList<string> Tags,
    int Version,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? CompletedAt)
{
    public bool IsCompleted => Status == ItemStatus.Done;
}

public sealed record ScratchItemCountsDto(
    int Total,
    int Open,
    int InProgress,
    int Done,
    int HighPriorityOpen);

public sealed record ScratchItemListResponse(
    IReadOnlyList<ScratchItemDto> Items,
    int TotalCount,
    ScratchItemCountsDto Counts,
    IReadOnlyList<string> Categories);

public sealed record CreateScratchItemRequest(
    string? Title = null,
    string? Description = null,
    ItemStatus? Status = null,
    ItemPriority? Priority = null,
    string? Category = null,
    IReadOnlyList<string>? Tags = null);

public sealed record UpdateScratchItemRequest(
    string? Title = null,
    string? Description = null,
    ItemStatus? Status = null,
    ItemPriority? Priority = null,
    string? Category = null,
    IReadOnlyList<string>? Tags = null,
    int? Version = null);

public sealed record UpdateScratchItemStatusRequest(
    ItemStatus? Status = null,
    int? Version = null);

public sealed record ToggleScratchItemRequest(
    int? Version = null);

public sealed record ScratchItemQuery(
    string? Status = null,
    string? Priority = null,
    string? Category = null,
    string? Q = null,
    string? Sort = null);

public sealed record NormalizedScratchItemQuery(
    ItemStatus? Status,
    ItemPriority? Priority,
    string? Category,
    string? SearchTerm,
    ItemSort Sort);

public sealed record HealthStatusDto(
    string Status,
    IReadOnlyDictionary<string, string> Checks,
    DateTimeOffset TimestampUtc);
