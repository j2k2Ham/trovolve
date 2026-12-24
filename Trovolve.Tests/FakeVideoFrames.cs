using Trovolve.Domain.Services;

namespace Trovolve.Tests;

/// <summary>Stills of videos as a test gives them; none unless it does.</summary>
internal sealed class FakeVideoFrames : IVideoFrames
{
    /// <summary>The still of a video, by its path and the size asked.</summary>
    public Func<string, int, byte[]?> Still { get; set; } = (_, _) => null;

    /// <summary>How many times each video was asked for.</summary>
    public List<(string Path, int Edge)> Asked { get; } = [];

    /// <inheritdoc />
    public Task<byte[]?> FrameAsync(string path, int maxEdge, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Asked.Add((path, maxEdge));
        return Task.FromResult(Still(path, maxEdge));
    }
}
