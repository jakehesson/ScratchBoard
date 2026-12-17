using ScratchBoard.Engines;
using ScratchBoard.ResourceAccess;
using ScratchBoard.Utilities.Abstractions;
using ScratchBoard.Utilities.Contracts;

namespace ScratchBoard.Managers;

internal sealed class ScratchItemManager(
    IScratchItemAccess itemAccess,
    IScratchItemRulesEngine rulesEngine) : IScratchItemManager
{
    public async Task<Result<ScratchItemListResponse>> ListAsync(
        ScratchItemQuery query,
        CancellationToken cancellationToken = default)
    {
        var normalizedResult = rulesEngine.NormalizeQuery(query);
        if (normalizedResult.IsFailure)
        {
            return Result<ScratchItemListResponse>.Failure(normalizedResult.Error!);
        }

        var response = await itemAccess
            .QueryAsync(normalizedResult.Value, cancellationToken)
            .ConfigureAwait(false);

        return Result<ScratchItemListResponse>.Success(response);
    }

    public async Task<Result<ScratchItemDto>> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var item = await itemAccess
            .GetByIdAsync(id, cancellationToken)
            .ConfigureAwait(false);

        return item is null
            ? Result<ScratchItemDto>.Failure(AppError.NotFound(id))
            : Result<ScratchItemDto>.Success(item);
    }

    public async Task<Result<ScratchItemDto>> CreateAsync(
        CreateScratchItemRequest request,
        CancellationToken cancellationToken = default)
    {
        var buildResult = rulesEngine.ValidateAndBuildNew(request);
        if (buildResult.IsFailure)
        {
            return buildResult;
        }

        var created = await itemAccess
            .CreateAsync(buildResult.Value, cancellationToken)
            .ConfigureAwait(false);

        return Result<ScratchItemDto>.Success(created);
    }

    public async Task<Result<ScratchItemDto>> UpdateAsync(
        Guid id,
        UpdateScratchItemRequest request,
        CancellationToken cancellationToken = default)
    {
        var existing = await itemAccess
            .GetByIdAsync(id, cancellationToken)
            .ConfigureAwait(false);

        if (existing is null)
        {
            return Result<ScratchItemDto>.Failure(AppError.NotFound(id));
        }

        var applyResult = rulesEngine.ValidateAndApplyUpdate(existing, request);
        if (applyResult.IsFailure)
        {
            return applyResult;
        }

        return await itemAccess
            .UpdateAsync(applyResult.Value, existing.Version, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<Result<ScratchItemDto>> ToggleCompleteAsync(
        Guid id,
        ToggleScratchItemRequest? request,
        CancellationToken cancellationToken = default)
    {
        var existing = await itemAccess
            .GetByIdAsync(id, cancellationToken)
            .ConfigureAwait(false);

        if (existing is null)
        {
            return Result<ScratchItemDto>.Failure(AppError.NotFound(id));
        }

        var toggleResult = rulesEngine.ToggleCompletion(existing, request?.Version);
        if (toggleResult.IsFailure)
        {
            return toggleResult;
        }

        return await itemAccess
            .UpdateAsync(toggleResult.Value, existing.Version, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<Result<ScratchItemDto>> UpdateStatusAsync(
        Guid id,
        UpdateScratchItemStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var existing = await itemAccess
            .GetByIdAsync(id, cancellationToken)
            .ConfigureAwait(false);

        if (existing is null)
        {
            return Result<ScratchItemDto>.Failure(AppError.NotFound(id));
        }

        var transitionResult = rulesEngine.TransitionStatus(existing, request);
        if (transitionResult.IsFailure)
        {
            return transitionResult;
        }

        return await itemAccess
            .UpdateAsync(transitionResult.Value, existing.Version, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<Result> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var deleted = await itemAccess
            .DeleteAsync(id, cancellationToken)
            .ConfigureAwait(false);

        return deleted
            ? Result.Success()
            : Result.Failure(AppError.NotFound(id));
    }
}
