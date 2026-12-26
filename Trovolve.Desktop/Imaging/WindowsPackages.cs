using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Trovolve.Desktop.Imaging;

/// <summary>
/// Which of the Microsoft Store's extensions this person has. Windows Imaging Component cannot be asked: its error codes
/// for a missing extension are not the same from one Windows to the next.
/// </summary>
[SupportedOSPlatform("windows")]
[ExcludeFromCodeCoverage(Justification = "Asks Windows, so it runs on Windows alone, where a HEIC the reader leaves to Windows comes here. What is said of the answer is in WindowsExtensions, tested everywhere.")]
internal static class WindowsPackages
{
    /// <summary>HEIF Image Extensions, by the name of its package family.</summary>
    public const string HeifImageExtensions = "Microsoft.HEIFImageExtension_8wekyb3d8bbwe";

    /// <summary>HEVC Video Extensions, by the name of each edition's package family: the one the Store sells, and the one PC makers and Windows bring.</summary>
    public static readonly string[] HevcVideoExtensions = ["Microsoft.HEVCVideoExtensions_8wekyb3d8bbwe", "Microsoft.HEVCVideoExtension_8wekyb3d8bbwe"];

    /// <summary>Whether a package of the family is installed for the person running Trovolve.</summary>
    public static bool IsInstalled(string family)
    {
        // With no room given for their names, it only counts them; that it says there was no room is no failure.
        int count = 0, room = 0;
        _ = GetPackagesByPackageFamily(family, ref count, IntPtr.Zero, ref room, IntPtr.Zero);
        return count > 0;
    }

    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int GetPackagesByPackageFamily(string family, ref int count, IntPtr names, ref int room, IntPtr buffer);
}
