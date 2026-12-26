using Trovolve.Domain.Services;

namespace Trovolve.Desktop.Imaging;

/// <summary>
/// What Windows lacks to decode HEVC, by what it says of itself. HEVC Video Extensions may be installed while Trovolve
/// runs: Windows then either lists their decoder at once or only to programs opened since, and Trovolve says which. Made as
/// Trovolve starts, as what was installed by then is what tells the two apart.
/// </summary>
/// <param name="starts">Whether Media Foundation is there and starts.</param>
/// <param name="listed">Whether it lists an HEVC decoder to this program.</param>
/// <param name="installed">Whether the package of HEVC Video Extensions is installed.</param>
public sealed class HevcExtensions(Func<bool> starts, Func<bool> listed, Func<bool> installed)
{
    // Of an extension that was there from the start and still gives no decoder, opening Trovolve again makes nothing better.
    private readonly bool _installedBefore = installed();

    /// <summary>What is missing now; null for nothing.</summary>
    public SystemPart? Missing()
    {
        if (!starts()) return SystemPart.MediaFeaturePack;
        if (listed()) return null;
        return !_installedBefore && installed() ? SystemPart.TrovolveOpenedAgain : SystemPart.HevcVideoExtensions;
    }
}
