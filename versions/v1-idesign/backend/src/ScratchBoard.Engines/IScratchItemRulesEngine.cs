using ScratchBoard.Utilities.Abstractions;
using ScratchBoard.Utilities.Contracts;

namespace ScratchBoard.Engines;

public interface IScratchItemRulesEngine
{
    Result<NormalizedScratchItemQuery> NormalizeQuery(ScratchItemQuery query);

    Result<ScratchItemDto> ValidateAndBuildNew(CreateScratchItemRequest request);

    Result<ScratchItemDto> ValidateAndApplyUpdate(
        ScratchItemDto existing,
        UpdateScratchItemRequest request);

    Result<ScratchItemDto> ToggleCompletion(
        ScratchItemDto existing,
        int? expectedVersion);

    Result<ScratchItemDto> TransitionStatus(
        ScratchItemDto existing,
        UpdateScratchItemStatusRequest request);
}
