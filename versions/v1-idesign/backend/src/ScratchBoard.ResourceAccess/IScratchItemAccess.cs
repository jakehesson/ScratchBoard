using ScratchBoard.Utilities.Abstractions;
using ScratchBoard.Utilities.Contracts;

namespace ScratchBoard.ResourceAccess;

public interface IScratchItemAccess
{
    Task<ScratchItemListResponse> QueryAsync(
        NormalizedScratchItemQuery query,
        CancellationToken cancellationToken = default);

    Task<ScratchItemDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<ScratchItemDto> CreateAsync(
        ScratchItemDto item,
        CancellationToken cancellationToken = default);

    Task<Result<ScratchItemDto>> UpdateAsync(
        ScratchItemDto item,
        int expectedVersion,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<bool> CheckHealthAsync(
        CancellationToken cancellationToken = default);
}
