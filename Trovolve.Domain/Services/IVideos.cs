namespace Trovolve.Domain.Services;

/// <summary>A still picture of a video, made by the device's own video decoder, so that a video is shown by what is in it.</summary>
public interface IVideoFrames
{
    /// <summary>
    /// A JPEG of a frame near the start of the video at <paramref name="path"/>, upright, about <paramref name="maxEdge"/>
    /// pixels on its long side; null when the device cannot make one, as of a video in a format it does not play.
    /// </summary>
    /// <exception cref="IOException">The video could not be read.</exception>
    Task<byte[]?> FrameAsync(string path, int maxEdge, CancellationToken ct);
}

/// <summary>A phone's own video player, shown over the page.</summary>
public interface IVideoPlayer
{
    /// <summary>Plays the video at <paramref name="path"/>, fetched from the cloud as it plays when it is kept there; done once the player is shown.</summary>
    /// <exception cref="IOException">It is not there, or the phone could not play it.</exception>
    Task PlayAsync(string path, CancellationToken ct);
}
