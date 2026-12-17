using ScratchBoard.Utilities.Contracts;

namespace ScratchBoard.Resources;

/// <summary>
/// Physical persistence entity mapped to the <c>scratch_items</c> SQLite table.
/// </summary>
public sealed class ScratchItemEntity
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public ItemStatus Status { get; set; } = ItemStatus.Open;
    public ItemPriority Priority { get; set; } = ItemPriority.Medium;
    public string? Category { get; set; }
    public string TagsJson { get; set; } = "[]";
    public int Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}
