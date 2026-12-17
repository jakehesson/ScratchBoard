using ScratchBoard.ResourceAccess;

namespace ScratchBoard.Managers;

internal sealed class DatabaseInitializer(IDatabaseBootstrap bootstrap) : IDatabaseInitializer
{
    public Task InitializeAsync(CancellationToken cancellationToken = default) =>
        bootstrap.InitializeAsync(cancellationToken);
}
