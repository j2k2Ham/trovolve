using Trovolve.Domain.Services;

namespace Trovolve.Desktop.Imaging;

/// <summary>
/// What the system lacks to read a kind of picture, looked for no more often than it needs to be: a scan asks for each of
/// thousands of photos, and the page each time it draws them. Once nothing is missing it is not looked for again.
/// </summary>
/// <param name="look">Asks the system what is missing; null for nothing.</param>
/// <param name="time">The clock.</param>
public sealed class MissingPart(Func<SystemPart?> look, TimeProvider time)
{
    /// <summary>How long an answer that something is missing stands, so that what the person adds is there by the time they are back from the Store.</summary>
    public static readonly TimeSpan LooksEvery = TimeSpan.FromSeconds(1);

    private readonly Lock _looking = new();
    private DateTimeOffset _lookAgain = DateTimeOffset.MinValue;
    private SystemPart? _missing;

    /// <summary>What is missing now; null for nothing.</summary>
    public SystemPart? Now
    {
        get
        {
            lock (_looking)
            {
                if (time.GetUtcNow() < _lookAgain) return _missing;
                _missing = look();
                _lookAgain = _missing is null ? DateTimeOffset.MaxValue : time.GetUtcNow() + LooksEvery;
                return _missing;
            }
        }
    }
}
