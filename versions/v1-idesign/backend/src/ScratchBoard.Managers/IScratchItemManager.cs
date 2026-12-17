using ScratchBoard.Utilities.Abstractions;
using ScratchBoard.Utilities.Contracts;

namespace ScratchBoard.Managers;

public interface IScratchItemManager
{
    Task<Result<ScratchItemListResponse>> ListAsync(
        ScratchItemQuery query,
        CancellationToken cancellationToken = default);

    Task<Result<ScratchItemDto>> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<Result<ScratchItemDto>> CreateAsync(
        CreateScratchItemRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<ScratchItemDto>> UpdateAsync(
        Guid id,
        UpdateScratchItemRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<ScratchItemDto>> ToggleCompleteAsync(
        Guid id,
        ToggleScratchItemRequest? request,
        CancellationToken cancellationToken = default);

    Task<Result<ScratchItemDto>> UpdateStatusAsync(
        Guid id,
        UpdateScratchItemStatusRequest request,
        CancellationToken cancellationToken = default);

    Task<Result> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}
