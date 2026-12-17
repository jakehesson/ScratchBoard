namespace ScratchBoard.ResourceAccess;

public interface IDatabaseBootstrap
{
    Task InitializeAsync(CancellationToken cancellationToken = default);
}
