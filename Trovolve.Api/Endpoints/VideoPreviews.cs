using Trovolve.Domain.Services;

namespace Trovolve.Api.Endpoints;

/// <summary>The still pictures shown for videos: a small one, made once and kept with the other previews, and a large one for the viewer.</summary>
internal sealed class VideoPreviews
{
    private const int LargeEdge = 1600;
    // A page asks for dozens at once, and each takes the video decoder: they are made a few at a time.
    private readonly SemaphoreSlim _making = new(3);
    private readonly IVideoFrames _frames;
    private readonly IThumbnailStore _kept;

    /// <summary>Stills made by <paramref name="frames"/>, the small ones kept in <paramref name="kept"/>.</summary>
    public VideoPreviews(IVideoFrames frames, IThumbnailStore kept)
    {
        _frames = frames;
        _kept = kept;
    }

    /// <summary>The small still of a video, kept under <paramref name="key"/>; null when none can be made.</summary>
    public async Task<byte[]?> SmallAsync(string path, string key, CancellationToken ct)
    {
        if (await _kept.GetAsync(key, ct) is { } kept) return kept;
        var made = await MakeAsync(path, ImageFingerprint.ThumbnailEdge, ct);
        if (made is not null) await _kept.SaveAsync(key, made, ct);
        return made;
    }

    /// <summary>The large still of a video; null when none can be made.</summary>
    public Task<byte[]?> LargeAsync(string path, CancellationToken ct) => MakeAsync(path, LargeEdge, ct);

    private async Task<byte[]?> MakeAsync(string path, int edge, CancellationToken ct)
    {
        await _making.WaitAsync(ct);
        try { return await _frames.FrameAsync(path, edge, ct); }
        // A video that cannot be read has no still to show.
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        finally { _making.Release(); }
    }
}
