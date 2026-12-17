using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ScratchBoard.ResourceAccess.Persistence;
using ScratchBoard.Resources;
using ScratchBoard.Utilities.Abstractions;
using ScratchBoard.Utilities.Contracts;

namespace ScratchBoard.ResourceAccess;

internal sealed class ScratchItemAccess(ScratchBoardDbContext dbContext) : IScratchItemAccess
{
    public async Task<ScratchItemListResponse> QueryAsync(
        NormalizedScratchItemQuery query,
        CancellationToken cancellationToken = default)
    {
        var groupedCounts = await dbContext.ScratchItems
            .AsNoTracking()
            .GroupBy(x => new { x.Status, x.Priority })
            .Select(g => new
            {
                g.Key.Status,
                g.Key.Priority,
                Count = g.Count()
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var total = 0;
        var open = 0;
        var inProgress = 0;
        var done = 0;
        var highPriorityOpen = 0;

        foreach (var bucket in groupedCounts)
        {
            total += bucket.Count;
            switch (bucket.Status)
            {
                case ItemStatus.Open:
                    open += bucket.Count;
                    break;
                case ItemStatus.InProgress:
                    inProgress += bucket.Count;
                    break;
                case ItemStatus.Done:
                    done += bucket.Count;
                    break;
            }

            if (bucket.Priority == ItemPriority.High && bucket.Status != ItemStatus.Done)
            {
                highPriorityOpen += bucket.Count;
            }
        }

        var counts = new ScratchItemCountsDto(total, open, inProgress, done, highPriorityOpen);

        var rawCategories = await dbContext.ScratchItems
            .AsNoTracking()
            .Where(x => x.Category != null)
            .Select(x => x.Category!)
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var categories = rawCategories
            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => c, StringComparer.Ordinal)
            .ToArray();

        IQueryable<ScratchItemEntity> dbQuery = dbContext.ScratchItems.AsNoTracking();

        if (query.Status.HasValue)
        {
            var status = query.Status.Value;
            dbQuery = dbQuery.Where(x => x.Status == status);
        }

        if (query.Priority.HasValue)
        {
            var priority = query.Priority.Value;
            dbQuery = dbQuery.Where(x => x.Priority == priority);
        }

        // Order by UpdatedAt DESC in SQL using the ISO-8601 UTC string index.
        var candidates = await dbQuery
            .OrderByDescending(x => x.UpdatedAt)
            .ThenByDescending(x => x.CreatedAt)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        IEnumerable<ScratchItemDto> items = candidates.Select(ToDto);

        if (!string.IsNullOrEmpty(query.Category))
        {
            var targetCategory = query.Category;
            items = items.Where(x => string.Equals(x.Category, targetCategory, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrEmpty(query.SearchTerm))
        {
            var term = query.SearchTerm;
            items = items.Where(x => MatchesSearch(x, term));
        }

        var sortedItems = ApplySort(items, query.Sort).ToArray();

        return new ScratchItemListResponse(
            sortedItems,
            sortedItems.Length,
            counts,
            categories);
    }

    public async Task<ScratchItemDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.ScratchItems
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            .ConfigureAwait(false);

        return entity is null ? null : ToDto(entity);
    }

    public async Task<ScratchItemDto> CreateAsync(
        ScratchItemDto item,
        CancellationToken cancellationToken = default)
    {
        var entity = ToEntity(item);
        dbContext.ScratchItems.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        dbContext.ChangeTracker.Clear();
        return ToDto(entity);
    }

    public async Task<Result<ScratchItemDto>> UpdateAsync(
        ScratchItemDto item,
        int expectedVersion,
        CancellationToken cancellationToken = default)
    {
        var entity = ToEntity(item);
        var entry = dbContext.Attach(entity);
        entry.State = EntityState.Modified;
        entry.Property(x => x.CreatedAt).IsModified = false;
        entry.Property(x => x.Version).OriginalValue = expectedVersion;
        entry.Property(x => x.Version).CurrentValue = item.Version;

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            dbContext.ChangeTracker.Clear();
            return Result<ScratchItemDto>.Success(item);
        }
        catch (DbUpdateConcurrencyException)
        {
            dbContext.ChangeTracker.Clear();
            var stillExists = await dbContext.ScratchItems
                .AsNoTracking()
                .AnyAsync(x => x.Id == item.Id, cancellationToken)
                .ConfigureAwait(false);

            return stillExists
                ? Result<ScratchItemDto>.Failure(AppError.Conflict())
                : Result<ScratchItemDto>.Failure(AppError.NotFound(item.Id));
        }
    }

    public async Task<bool> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var affected = await dbContext.ScratchItems
            .Where(x => x.Id == id)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        return affected > 0;
    }

    public async Task<bool> CheckHealthAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await dbContext.Database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                await using var command = dbContext.Database.GetDbConnection().CreateCommand();
                command.CommandText = "SELECT 1;";
                var scalar = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
                return Convert.ToInt32(scalar) == 1;
            }
            finally
            {
                await dbContext.Database.CloseConnectionAsync().ConfigureAwait(false);
            }
        }
        catch
        {
            return false;
        }
    }

    private static bool MatchesSearch(ScratchItemDto item, string term)
    {
        if (item.Title.Contains(term, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!string.IsNullOrEmpty(item.Description) &&
            item.Description.Contains(term, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!string.IsNullOrEmpty(item.Category) &&
            item.Category.Contains(term, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        foreach (var tag in item.Tags)
        {
            if (tag.Contains(term, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<ScratchItemDto> ApplySort(IEnumerable<ScratchItemDto> items, ItemSort sort) =>
        sort switch
        {
            ItemSort.UpdatedDesc => items
                .OrderByDescending(x => x.UpdatedAt)
                .ThenByDescending(x => x.CreatedAt),
            ItemSort.CreatedDesc => items
                .OrderByDescending(x => x.CreatedAt),
            ItemSort.PriorityDesc => items
                .OrderByDescending(x => x.Priority)
                .ThenByDescending(x => x.UpdatedAt),
            ItemSort.StatusAsc => items
                .OrderBy(x => x.Status)
                .ThenByDescending(x => x.Priority)
                .ThenByDescending(x => x.UpdatedAt),
            ItemSort.TitleAsc => items
                .OrderBy(x => x.Title, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.Title, StringComparer.Ordinal)
                .ThenByDescending(x => x.UpdatedAt),
            _ => items
                .OrderByDescending(x => x.UpdatedAt)
                .ThenByDescending(x => x.CreatedAt)
        };

    private static ScratchItemDto ToDto(ScratchItemEntity entity)
    {
        var tags = DeserializeTags(entity.TagsJson);
        return new ScratchItemDto(
            entity.Id,
            entity.Title,
            entity.Description,
            entity.Status,
            entity.Priority,
            entity.Category,
            tags,
            entity.Version,
            entity.CreatedAt,
            entity.UpdatedAt,
            entity.CompletedAt);
    }

    private static ScratchItemEntity ToEntity(ScratchItemDto dto) =>
        new()
        {
            Id = dto.Id,
            Title = dto.Title,
            Description = dto.Description,
            Status = dto.Status,
            Priority = dto.Priority,
            Category = dto.Category,
            TagsJson = JsonSerializer.Serialize(dto.Tags),
            Version = dto.Version,
            CreatedAt = dto.CreatedAt.ToUniversalTime(),
            UpdatedAt = dto.UpdatedAt.ToUniversalTime(),
            CompletedAt = dto.CompletedAt?.ToUniversalTime()
        };

    private static IReadOnlyList<string> DeserializeTags(string tagsJson)
    {
        if (string.IsNullOrWhiteSpace(tagsJson))
        {
            return [];
        }

        return JsonSerializer.Deserialize<string[]>(tagsJson) ?? [];
    }
}
