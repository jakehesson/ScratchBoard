using ScratchBoard.Utilities.Abstractions;
using ScratchBoard.Utilities.Contracts;

namespace ScratchBoard.Engines;

internal sealed class ScratchItemRulesEngine(IClock clock) : IScratchItemRulesEngine
{
    public Result<NormalizedScratchItemQuery> NormalizeQuery(ScratchItemQuery query)
    {
        var errors = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        ItemStatus? status = null;
        var rawStatus = query.Status?.Trim();
        if (!string.IsNullOrEmpty(rawStatus) && !string.Equals(rawStatus, "all", StringComparison.Ordinal))
        {
            if (ScratchItemEnumCodec.TryParseStatus(rawStatus, out var parsedStatus))
            {
                status = parsedStatus;
            }
            else
            {
                AddError(errors, "status", "Status filter must be 'open', 'in_progress', 'done', or 'all'.");
            }
        }

        ItemPriority? priority = null;
        var rawPriority = query.Priority?.Trim();
        if (!string.IsNullOrEmpty(rawPriority) && !string.Equals(rawPriority, "all", StringComparison.Ordinal))
        {
            if (ScratchItemEnumCodec.TryParsePriority(rawPriority, out var parsedPriority))
            {
                priority = parsedPriority;
            }
            else
            {
                AddError(errors, "priority", "Priority filter must be 'low', 'medium', 'high', or 'all'.");
            }
        }

        var category = NormalizeOptionalText(query.Category);
        if (category is not null && category.Length > ScratchItemConstraints.MaxCategoryLength)
        {
            AddError(errors, "category", $"Category filter must not exceed {ScratchItemConstraints.MaxCategoryLength} characters.");
        }

        var searchTerm = NormalizeOptionalText(query.Q);
        if (searchTerm is not null && searchTerm.Length > ScratchItemConstraints.MaxSearchQueryLength)
        {
            AddError(errors, "q", $"Search query must not exceed {ScratchItemConstraints.MaxSearchQueryLength} characters.");
        }

        var sort = ItemSort.UpdatedDesc;
        var rawSort = query.Sort?.Trim();
        if (!string.IsNullOrEmpty(rawSort))
        {
            if (ScratchItemEnumCodec.TryParseSort(rawSort, out var parsedSort))
            {
                sort = parsedSort;
            }
            else
            {
                AddError(errors, "sort", "Sort must be 'updated_desc', 'created_desc', 'priority_desc', 'status_asc', or 'title_asc'.");
            }
        }

        if (errors.Count > 0)
        {
            return Result<NormalizedScratchItemQuery>.Failure(ToValidationError(errors));
        }

        return Result<NormalizedScratchItemQuery>.Success(
            new NormalizedScratchItemQuery(status, priority, category, searchTerm, sort));
    }

    public Result<ScratchItemDto> ValidateAndBuildNew(CreateScratchItemRequest request)
    {
        var errors = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        var title = ValidateTitle(request.Title, errors);
        var description = ValidateDescription(request.Description, errors);
        var category = ValidateCategory(request.Category, errors);
        var tags = ValidateAndNormalizeTags(request.Tags, errors);

        if (errors.Count > 0)
        {
            return Result<ScratchItemDto>.Failure(ToValidationError(errors));
        }

        var status = request.Status ?? ItemStatus.Open;
        var priority = request.Priority ?? ItemPriority.Medium;
        var now = clock.UtcNow.ToUniversalTime();
        DateTimeOffset? completedAt = status == ItemStatus.Done ? now : null;

        var item = new ScratchItemDto(
            Guid.NewGuid(),
            title,
            description,
            status,
            priority,
            category,
            tags,
            Version: 1,
            CreatedAt: now,
            UpdatedAt: now,
            CompletedAt: completedAt);

        return Result<ScratchItemDto>.Success(item);
    }

    public Result<ScratchItemDto> ValidateAndApplyUpdate(
        ScratchItemDto existing,
        UpdateScratchItemRequest request)
    {
        var errors = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        var title = ValidateTitle(request.Title, errors);
        var description = ValidateDescription(request.Description, errors);
        var category = ValidateCategory(request.Category, errors);
        var tags = ValidateAndNormalizeTags(request.Tags, errors);

        if (!request.Status.HasValue)
        {
            AddError(errors, "status", "Status is required.");
        }

        if (!request.Priority.HasValue)
        {
            AddError(errors, "priority", "Priority is required.");
        }

        ValidateVersion(request.Version, errors);

        if (errors.Count > 0)
        {
            return Result<ScratchItemDto>.Failure(ToValidationError(errors));
        }

        if (request.Version.HasValue && request.Version.Value != existing.Version)
        {
            return Result<ScratchItemDto>.Failure(AppError.Conflict());
        }

        var now = clock.UtcNow.ToUniversalTime();
        var nextStatus = request.Status!.Value;
        var completedAt = ResolveCompletedAt(existing.Status, existing.CompletedAt, nextStatus, now);

        var updated = existing with
        {
            Title = title,
            Description = description,
            Status = nextStatus,
            Priority = request.Priority!.Value,
            Category = category,
            Tags = tags,
            Version = existing.Version + 1,
            UpdatedAt = now,
            CompletedAt = completedAt
        };

        return Result<ScratchItemDto>.Success(updated);
    }

    public Result<ScratchItemDto> ToggleCompletion(
        ScratchItemDto existing,
        int? expectedVersion)
    {
        var errors = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        ValidateVersion(expectedVersion, errors);

        if (errors.Count > 0)
        {
            return Result<ScratchItemDto>.Failure(ToValidationError(errors));
        }

        if (expectedVersion.HasValue && expectedVersion.Value != existing.Version)
        {
            return Result<ScratchItemDto>.Failure(AppError.Conflict());
        }

        var now = clock.UtcNow.ToUniversalTime();
        var nextStatus = existing.Status == ItemStatus.Done
            ? ItemStatus.Open
            : ItemStatus.Done;
        DateTimeOffset? completedAt = nextStatus == ItemStatus.Done ? now : null;

        var updated = existing with
        {
            Status = nextStatus,
            Version = existing.Version + 1,
            UpdatedAt = now,
            CompletedAt = completedAt
        };

        return Result<ScratchItemDto>.Success(updated);
    }

    public Result<ScratchItemDto> TransitionStatus(
        ScratchItemDto existing,
        UpdateScratchItemStatusRequest request)
    {
        var errors = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        if (!request.Status.HasValue)
        {
            AddError(errors, "status", "Status is required.");
        }

        ValidateVersion(request.Version, errors);

        if (errors.Count > 0)
        {
            return Result<ScratchItemDto>.Failure(ToValidationError(errors));
        }

        if (request.Version.HasValue && request.Version.Value != existing.Version)
        {
            return Result<ScratchItemDto>.Failure(AppError.Conflict());
        }

        var now = clock.UtcNow.ToUniversalTime();
        var nextStatus = request.Status!.Value;
        var completedAt = ResolveCompletedAt(existing.Status, existing.CompletedAt, nextStatus, now);

        var updated = existing with
        {
            Status = nextStatus,
            Version = existing.Version + 1,
            UpdatedAt = now,
            CompletedAt = completedAt
        };

        return Result<ScratchItemDto>.Success(updated);
    }

    private static DateTimeOffset? ResolveCompletedAt(
        ItemStatus previousStatus,
        DateTimeOffset? previousCompletedAt,
        ItemStatus nextStatus,
        DateTimeOffset now)
    {
        if (nextStatus == ItemStatus.Done)
        {
            return previousStatus == ItemStatus.Done
                ? previousCompletedAt ?? now
                : now;
        }

        return null;
    }

    private static string ValidateTitle(string? rawTitle, Dictionary<string, List<string>> errors)
    {
        var title = rawTitle?.Trim() ?? string.Empty;
        if (title.Length < ScratchItemConstraints.MinTitleLength)
        {
            AddError(errors, "title", $"Title must be between {ScratchItemConstraints.MinTitleLength} and {ScratchItemConstraints.MaxTitleLength} characters.");
        }
        else if (title.Length > ScratchItemConstraints.MaxTitleLength)
        {
            AddError(errors, "title", $"Title must not exceed {ScratchItemConstraints.MaxTitleLength} characters.");
        }

        return title;
    }

    private static string? ValidateDescription(string? rawDescription, Dictionary<string, List<string>> errors)
    {
        var description = NormalizeOptionalText(rawDescription);
        if (description is not null && description.Length > ScratchItemConstraints.MaxDescriptionLength)
        {
            AddError(errors, "description", $"Description must not exceed {ScratchItemConstraints.MaxDescriptionLength} characters.");
        }

        return description;
    }

    private static string? ValidateCategory(string? rawCategory, Dictionary<string, List<string>> errors)
    {
        var category = NormalizeOptionalText(rawCategory);
        if (category is not null && category.Length > ScratchItemConstraints.MaxCategoryLength)
        {
            AddError(errors, "category", $"Category must not exceed {ScratchItemConstraints.MaxCategoryLength} characters.");
        }

        return category;
    }

    private static IReadOnlyList<string> ValidateAndNormalizeTags(
        IReadOnlyList<string>? rawTags,
        Dictionary<string, List<string>> errors)
    {
        if (rawTags is null || rawTags.Count == 0)
        {
            return [];
        }

        var normalized = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var hasTagTooLongError = false;

        foreach (var rawTag in rawTags)
        {
            if (string.IsNullOrWhiteSpace(rawTag))
            {
                continue;
            }

            var trimmed = rawTag.Trim();
            if (trimmed.Length > ScratchItemConstraints.MaxTagLength)
            {
                if (!hasTagTooLongError)
                {
                    AddError(errors, "tags", $"Each tag must not exceed {ScratchItemConstraints.MaxTagLength} characters.");
                    hasTagTooLongError = true;
                }

                continue;
            }

            if (seen.Add(trimmed))
            {
                normalized.Add(trimmed);
            }
        }

        if (normalized.Count > ScratchItemConstraints.MaxTagCount)
        {
            AddError(errors, "tags", $"At most {ScratchItemConstraints.MaxTagCount} unique tags are allowed.");
        }

        return normalized;
    }

    private static void ValidateVersion(int? version, Dictionary<string, List<string>> errors)
    {
        if (version.HasValue && version.Value < ScratchItemConstraints.MinVersion)
        {
            AddError(errors, "version", $"Version must be at least {ScratchItemConstraints.MinVersion}.");
        }
    }

    private static string? NormalizeOptionalText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Trim();
    }

    private static void AddError(Dictionary<string, List<string>> errors, string field, string message)
    {
        if (!errors.TryGetValue(field, out var list))
        {
            list = [];
            errors[field] = list;
        }

        list.Add(message);
    }

    private static AppError ToValidationError(Dictionary<string, List<string>> errors) =>
        AppError.Validation(
            errors.ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value.ToArray(),
                StringComparer.Ordinal));
}
