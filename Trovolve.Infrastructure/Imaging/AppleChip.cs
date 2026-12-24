using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Trovolve.Infrastructure.Imaging;

/// <summary>
/// The family of the Mac's, iPhone's or iPad's chip. ImageIO decodes HEIC and JPEG in the chip's own hardware, and each
/// family's gives slightly different pixels (docs/adr/0003), so a record names it beside ImageIO.
/// </summary>
[SupportedOSPlatform("macos"), SupportedOSPlatform("ios")]
[ExcludeFromCodeCoverage(Justification = "Asks Apple's own system, which only a Mac, an iPhone or an iPad has: the picture decoders' tests run it on GitHub's Mac machines.")]
public static class AppleChip
{
    /// <summary>What a record says of a picture ImageIO read on this chip, whatever its format: "ImageIO, chip family DA33D83D".</summary>
    public static string ImageIO { get; } = $"ImageIO, chip family {Family()}";

    // Apple's own number for the family, the same for every chip of one; a system that will not say is one family.
    private static string Family()
    {
        nint size = sizeof(uint);
        return sysctlbyname("hw.cpufamily", out var family, ref size, IntPtr.Zero, 0) == 0 ? family.ToString("X8") : "unknown";
    }

    [DllImport("libc", ExactSpelling = true)]
    private static extern int sysctlbyname([MarshalAs(UnmanagedType.LPStr)] string name, out uint value, ref nint size, IntPtr newValue, nint newSize);
}
