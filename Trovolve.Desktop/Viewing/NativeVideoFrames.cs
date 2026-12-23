using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Trovolve.Desktop.Viewing;

/// <summary>The systems' own ways to a video's picture: Quick Look's command on a Mac, the shell's thumbnails on Windows.</summary>
[ExcludeFromCodeCoverage(Justification = "The operating systems' own thumbnails, which only a run on Windows or a Mac reaches; the tests that run there (VideoFramesTests) call them, and ComputerVideoFrames decides when.")]
internal static class NativeVideoFrames
{
    /// <summary>Has Quick Look (<c>qlmanage</c>, part of macOS) write a PNG of the video at <paramref name="path"/> into <paramref name="folder"/>.</summary>
    public static async Task QuickLookAsync(string path, int edge, string folder, CancellationToken ct)
    {
        var asked = new ProcessStartInfo("/usr/bin/qlmanage") { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var part in new[] { "-t", "-s", edge.ToString(System.Globalization.CultureInfo.InvariantCulture), "-o", folder, path }) asked.ArgumentList.Add(part);
        using var quickLook = Process.Start(asked)!;
        try
        {
            // What it says is read, or it would wait for room to say more.
            await Task.WhenAll(quickLook.StandardOutput.ReadToEndAsync(ct), quickLook.StandardError.ReadToEndAsync(ct), quickLook.WaitForExitAsync(ct));
        }
        finally
        {
            if (!quickLook.HasExited) quickLook.Kill();
        }
    }

    // ---- Windows: IShellItemImageFactory, which File Explorer's own thumbnails come from.

    // The video's own picture or none, never the icon of the program that plays it; larger than asked is as well.
    private const int ThumbnailOnly = 0x8, BiggerSizeOk = 0x1;

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig]
        int GetImage(Extent size, int flags, out IntPtr bitmap);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Extent
    {
        public int Width;
        public int Height;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapHeader
    {
        public int Size;
        public int Width;
        public int Height;
        public short Planes;
        public short BitCount;
        public int Compression;
        public int SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public int ColoursUsed;
        public int ColoursImportant;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHCreateItemFromParsingName(string path, IntPtr context, in Guid kind, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory? item);

    [DllImport("gdi32.dll")]
    private static extern int GetDIBits(IntPtr screen, IntPtr bitmap, uint first, uint lines, byte[]? bits, ref BitmapHeader header, uint usage);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr bitmap);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr window);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr window, IntPtr screen);

    /// <summary>File Explorer's picture of the video at <paramref name="path"/>; null when it has none.</summary>
    public static ShellPicture? Shell(string path, int edge) => OperatingSystem.IsWindows() ? Explorer(path, edge) : null;

    [SupportedOSPlatform("windows")]
    private static ShellPicture? Explorer(string path, int edge)
    {
        if (SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out var item) != 0 || item is null) return null;
        try
        {
            if (item.GetImage(new Extent { Width = edge, Height = edge }, ThumbnailOnly | BiggerSizeOk, out var bitmap) != 0) return null;
            var screen = GetDC(IntPtr.Zero);
            try
            {
                var header = new BitmapHeader { Size = Marshal.SizeOf<BitmapHeader>() };
                // Asked with no room for the pixels, it says how large the picture is.
                if (GetDIBits(screen, bitmap, 0, 0, null, ref header, 0) == 0) return null;
                var (width, height) = (header.Width, Math.Abs(header.Height));
                // Four bytes a pixel, and, by the height being less than nothing, from the top row down.
                header = new BitmapHeader { Size = header.Size, Width = width, Height = -height, Planes = 1, BitCount = 32 };
                var pixels = new byte[width * height * 4];
                return GetDIBits(screen, bitmap, 0, (uint)height, pixels, ref header, 0) == 0 ? null : new ShellPicture(pixels, width, height);
            }
            finally
            {
                _ = ReleaseDC(IntPtr.Zero, screen);
                DeleteObject(bitmap);
            }
        }
        finally { Marshal.ReleaseComObject(item); }
    }
}
