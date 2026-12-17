using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ScratchBoard.Resources;
using ScratchBoard.Utilities.Contracts;

namespace ScratchBoard.ResourceAccess.Persistence;

internal sealed class ScratchItemEntityConfiguration : IEntityTypeConfiguration<ScratchItemEntity>
{
    public void Configure(EntityTypeBuilder<ScratchItemEntity> builder)
    {
        builder.ToTable("scratch_items", table =>
        {
            table.HasCheckConstraint(
                "CK_scratch_items_status",
                "status IN ('open', 'in_progress', 'done')");
            table.HasCheckConstraint(
                "CK_scratch_items_priority",
                "priority IN ('low', 'medium', 'high')");
            table.HasCheckConstraint(
                "CK_scratch_items_version",
                "version >= 1");
        });

        builder.HasKey(x => x.Id)
            .HasName("PK_scratch_items");

        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasColumnType("TEXT")
            .HasConversion(
                id => id.ToString("D"),
                str => Guid.Parse(str))
            .ValueGeneratedNever()
            .IsRequired();

        builder.Property(x => x.Title)
            .HasColumnName("title")
            .HasColumnType("TEXT")
            .IsRequired();

        builder.Property(x => x.Description)
            .HasColumnName("description")
            .HasColumnType("TEXT")
            .IsRequired(false);

        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasColumnType("TEXT")
            .HasDefaultValue(ItemStatus.Open)
            .HasSentinel((ItemStatus)(-1))
            .HasConversion(
                status => status.ToWireString(),
                raw => ParseStatus(raw))
            .IsRequired();

        builder.Property(x => x.Priority)
            .HasColumnName("priority")
            .HasColumnType("TEXT")
            .HasDefaultValue(ItemPriority.Medium)
            .HasSentinel((ItemPriority)(-1))
            .HasConversion(
                priority => priority.ToWireString(),
                raw => ParsePriority(raw))
            .IsRequired();

        builder.Property(x => x.Category)
            .HasColumnName("category")
            .HasColumnType("TEXT")
            .IsRequired(false);

        builder.Property(x => x.TagsJson)
            .HasColumnName("tags_json")
            .HasColumnType("TEXT")
            .HasDefaultValue("[]")
            .IsRequired();

        builder.Property(x => x.Version)
            .HasColumnName("version")
            .HasColumnType("INTEGER")
            .HasDefaultValue(1)
            .IsConcurrencyToken()
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("TEXT")
            .HasConversion<UtcIso8601DateTimeOffsetConverter>()
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("TEXT")
            .HasConversion<UtcIso8601DateTimeOffsetConverter>()
            .IsRequired();

        builder.Property(x => x.CompletedAt)
            .HasColumnName("completed_at")
            .HasColumnType("TEXT")
            .HasConversion<NullableUtcIso8601DateTimeOffsetConverter>()
            .IsRequired(false);

        builder.HasIndex(x => x.Status)
            .HasDatabaseName("IX_scratch_items_status");

        builder.HasIndex(x => x.Priority)
            .HasDatabaseName("IX_scratch_items_priority");

        builder.HasIndex(x => x.Category)
            .HasDatabaseName("IX_scratch_items_category");

        builder.HasIndex(x => x.UpdatedAt)
            .IsDescending()
            .HasDatabaseName("IX_scratch_items_updated_at");
    }

    private static ItemStatus ParseStatus(string raw) =>
        ScratchItemEnumCodec.TryParseStatus(raw, out var status)
            ? status
            : throw new InvalidOperationException($"Unexpected status value '{raw}' in scratch_items.");

    private static ItemPriority ParsePriority(string raw) =>
        ScratchItemEnumCodec.TryParsePriority(raw, out var priority)
            ? priority
            : throw new InvalidOperationException($"Unexpected priority value '{raw}' in scratch_items.");
}
