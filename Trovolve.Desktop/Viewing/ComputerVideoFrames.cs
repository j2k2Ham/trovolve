using System.Runtime.InteropServices;
using ImageMagick;
using Trovolve.Domain.Services;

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
    private const uint Quality = 82;
    // A video Quick Look cannot get through in this long is shown without a still.
    private static readonly TimeSpan Longest = TimeSpan.FromSeconds(20);

    private readonly bool _windows;
    private readonly bool _mac;
    private readonly Func<string, int, string, CancellationToken, Task> _quickLook;
    private readonly Func<string, int, ShellPicture?> _shell;

    /// <summary>The stills of the computer this runs on.</summary>
    public ComputerVideoFrames() : this(RuntimeInformation.IsOSPlatform, NativeVideoFrames.QuickLookAsync, NativeVideoFrames.Shell) { }

    /// <summary>Stills as the system that <paramref name="runningOn"/> describes would make them.</summary>
    /// <param name="runningOn">Whether the computer runs a system; a test answers for another computer than its own.</param>
    /// <param name="quickLook">Has Quick Look write a picture of a video, about so many pixels on its long side, into a folder.</param>
    /// <param name="shell">File Explorer's own picture of a video; null when it has none.</param>
    public ComputerVideoFrames(Func<OSPlatform, bool> runningOn, Func<string, int, string, CancellationToken, Task> quickLook, Func<string, int, ShellPicture?> shell)
    {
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
            using var picture = new MagickImage(made.FullName, MagickFormat.Png);
            return Jpeg(picture);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return null; }
        finally { folder.Delete(recursive: true); }
    }

    private byte[]? Shell(string path, int maxEdge)
    {
        if (_shell(path, maxEdge) is not { } shown) return null;
        using var picture = new MagickImage();
        picture.ReadPixels(shown.Bgrx, new PixelReadSettings((uint)shown.Width, (uint)shown.Height, StorageType.Char, "BGRP"));
        return Jpeg(picture);
    }

    private static byte[] Jpeg(MagickImage picture)
    {
        picture.Strip();
        // A JPEG has no transparency: what is clear is shown black, as around a video's own picture.
        picture.BackgroundColor = MagickColors.Black;
        picture.Alpha(AlphaAction.Remove);
        picture.Format = MagickFormat.Jpeg;
        picture.Quality = Quality;
        return picture.ToByteArray();
    }
}
