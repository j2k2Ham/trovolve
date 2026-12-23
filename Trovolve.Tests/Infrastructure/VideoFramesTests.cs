using System.Runtime.InteropServices;
using ImageMagick;
using Trovolve.Desktop.Viewing;

namespace Trovolve.Tests.Infrastructure;

/// <summary>Stills of videos on a computer: Quick Look's on a Mac, File Explorer's on Windows, none on Linux.</summary>
public class VideoFramesTests
{
    private static ComputerVideoFrames On(OSPlatform system, Func<string, int, string, CancellationToken, Task>? quickLook = null, Func<string, int, ShellPicture?>? shell = null)
        => new(p => p == system, quickLook ?? ((_, _, _, _) => Task.CompletedTask), shell ?? ((_, _) => null));

    [Test]
    public async Task On_A_Mac_Quick_Look_Writes_A_Picture_Which_Becomes_A_JPEG_And_Nothing_Is_Left_Behind(CancellationToken ct)
    {
        string? folder = null;
        var frames = On(OSPlatform.OSX, async (path, edge, into, token) =>
        {
            folder = into;
            using var made = new MagickImage(MagickColors.Teal, (uint)edge, 180) { Format = MagickFormat.Png };
            await File.WriteAllBytesAsync(Path.Combine(into, Path.GetFileName(path) + ".png"), made.ToByteArray(), token);
        });
        using var still = new MagickImage((await frames.FrameAsync("/photos/IMG_0003.MOV", 320, ct))!);
        await Assert.That((still.Format, still.Width, still.Height)).IsEqualTo((MagickFormat.Jpeg, 320u, 180u));
        await Assert.That(Directory.Exists(folder)).IsFalse();
        // One it cannot show is left without a picture.
        await Assert.That(await On(OSPlatform.OSX).FrameAsync("/photos/IMG_0003.MOV", 320, ct)).IsNull();
    }

    [Test]
    public async Task Quick_Look_Taking_Too_Long_Is_No_Picture_While_The_Person_Leaving_Stops_It(CancellationToken ct)
    {
        await Assert.That(await On(OSPlatform.OSX, (_, _, _, _) => throw new OperationCanceledException()).FrameAsync("/a.mov", 320, ct)).IsNull();
        using var left = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var frames = On(OSPlatform.OSX, async (_, _, _, token) =>
        {
            await left.CancelAsync();
            token.ThrowIfCancellationRequested();
        });
        await Assert.ThrowsAsync<OperationCanceledException>(() => frames.FrameAsync("/a.mov", 320, left.Token));
    }

    [Test]
    public async Task On_Windows_File_Explorers_Pixels_Become_A_JPEG_And_Linux_Has_None(CancellationToken ct)
    {
        // Two pixels: blue, then red.
        var frames = On(OSPlatform.Windows, shell: (_, _) => new ShellPicture([255, 0, 0, 0, 0, 0, 255, 0], 2, 1));
        using var still = new MagickImage((await frames.FrameAsync(@"C:\a.mp4", 320, ct))!);
        await Assert.That((still.Format, still.Width, still.Height)).IsEqualTo((MagickFormat.Jpeg, 2u, 1u));
        await Assert.That(await On(OSPlatform.Windows).FrameAsync(@"C:\a.mp4", 320, ct)).IsNull();
        await Assert.That(await On(OSPlatform.Linux).FrameAsync("/a.mp4", 320, ct)).IsNull();
    }

    [Test]
    public async Task This_Computer_Shows_A_Real_Video_By_What_Is_In_It(CancellationToken ct)
    {
        var file = Path.Combine(Path.GetTempPath(), $"trovolve-video-{Guid.NewGuid():N}.mp4");
        await File.WriteAllBytesAsync(file, MediaSamples.PlayableVideo, ct);
        try
        {
            var made = await new ComputerVideoFrames().FrameAsync(file, 320, ct);
            // Windows without its media features, as a server is, has none to give; Linux never has. A Mac always does.
            if (made is null)
            {
                await Assert.That(OperatingSystem.IsMacOS()).IsFalse();
                return;
            }
            using var still = new MagickImage(made);
            await Assert.That((still.Format, still.Width >= still.Height)).IsEqualTo((MagickFormat.Jpeg, true));
        }
        finally { File.Delete(file); }
    }
}
