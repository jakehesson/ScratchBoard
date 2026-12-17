namespace ScratchBoard.Utilities.Abstractions;

/// <summary>
/// Provides UTC timestamps for domain and persistence operations.
/// </summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

/// <summary>
/// Default system clock returning <see cref="DateTimeOffset.UtcNow"/>.
/// </summary>
public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
