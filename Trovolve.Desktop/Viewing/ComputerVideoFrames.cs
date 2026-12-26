using System.Runtime.InteropServices;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Desktop.Viewing;

/// <summary>A picture's pixels as Windows hands them over: blue, green, red and one unused byte each, from the top row down.</summary>
/// <param name="Bgrx">The pixels.</param>
/// <param name="Width">Pixels across.</param>
/// <param name="Height">Pixels down.</param>
public sealed record ShellPicture(byte[] Bgrx, int Width, int Height);

/// <summary>
/// Stills of videos as the computer itself shows them: Quick Look's on a Mac, File Explorer's on Windows. Linux, which
/// only the checks run on, is taken to have none. Trovolve bundles no video decoder.
/// </summary>
public sealed class ComputerVideoFrames : IVideoFrames
{
    // A video Quick Look cannot get through in this long is shown without a still.
    private static readonly TimeSpan Longest = TimeSpan.FromSeconds(20);

    private readonly IPictureDecoder _decoder;
    private readonly Func<DecodedPicture, byte[]> _jpeg;
    private readonly bool _windows;
    private readonly bool _mac;
    private readonly Func<string, int, string, CancellationToken, Task> _quickLook;
    private readonly Func<string, int, ShellPicture?> _shell;

    /// <summary>The stills of the computer this runs on.</summary>
    /// <param name="decoder">The system's decoder, which reads the picture Quick Look writes.</param>
    /// <param name="jpeg">Writes a still as the JPEG a browser is shown.</param>
    public ComputerVideoFrames(IPictureDecoder decoder, Func<DecodedPicture, byte[]> jpeg) : this(decoder, jpeg, RuntimeInformation.IsOSPlatform, NativeVideoFrames.QuickLookAsync, NativeVideoFrames.Shell) { }

    /// <summary>Stills as the system that <paramref name="runningOn"/> describes would make them.</summary>
    /// <param name="decoder">The system's decoder, which reads the picture Quick Look writes.</param>
    /// <param name="jpeg">Writes a still as the JPEG a browser is shown.</param>
    /// <param name="runningOn">Whether the computer runs a system; a test answers for another computer than its own.</param>
    /// <param name="quickLook">Has Quick Look write a picture of a video, about so many pixels on its long side, into a folder.</param>
    /// <param name="shell">File Explorer's own picture of a video; null when it has none.</param>
    public ComputerVideoFrames(IPictureDecoder decoder, Func<DecodedPicture, byte[]> jpeg, Func<OSPlatform, bool> runningOn, Func<string, int, string, CancellationToken, Task> quickLook, Func<string, int, ShellPicture?> shell)
    {
        _decoder = decoder;
        _jpeg = jpeg;
        _windows = runningOn(OSPlatform.Windows);
        _mac = !_windows && runningOn(OSPlatform.OSX);
        _quickLook = quickLook;
        _shell = shell;
    }

    /// <inheritdoc />
    public Task<byte[]?> FrameAsync(string path, int maxEdge, CancellationToken ct)
    {
        if (_mac) return QuickLookAsync(path, maxEdge, ct);
        return _windows ? Task.Run(() => Shell(path, maxEdge), ct) : Task.FromResult<byte[]?>(null);
    }

    private async Task<byte[]?> QuickLookAsync(string path, int maxEdge, CancellationToken ct)
    {
        var folder = Directory.CreateTempSubdirectory("trovolve-still-");
        using var tooLong = CancellationTokenSource.CreateLinkedTokenSource(ct);
        tooLong.CancelAfter(Longest);
        try
        {
            await _quickLook(path, maxEdge, folder.FullName, tooLong.Token);
            // Named after the video, with .png after it; nothing is written for one it cannot show.
            if (folder.EnumerateFiles("*.png").FirstOrDefault() is not { } made) return null;
            return _jpeg(await _decoder.DecodeAsync(await File.ReadAllBytesAsync(made.FullName, ct), PictureFormat.Png, ct));
        }
        // A picture Quick Look left unfinished is no still.
        catch (UnreadableImageException) { return null; }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return null; }
        finally { folder.Delete(recursive: true); }
    }

    private byte[]? Shell(string path, int maxEdge)
    {
        if (_shell(path, maxEdge) is not { } shown) return null;
        var rgb = new byte[shown.Width * shown.Height * 3];
        for (int from = 0, to = 0; to < rgb.Length; from += 4, to += 3) (rgb[to], rgb[to + 1], rgb[to + 2]) = (shown.Bgrx[from + 2], shown.Bgrx[from + 1], shown.Bgrx[from]);
        return _jpeg(new DecodedPicture(shown.Width, shown.Height, rgb));
    }
}
