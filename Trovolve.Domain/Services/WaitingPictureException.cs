namespace Trovolve.Domain.Services;

/// <summary>Why a picture waits: what this device cannot read in it, for now or for good. Kept with its record by number.</summary>
public enum WaitingReason
{
    /// <summary>It is a HEIC, and the system has no HEVC decoder yet.</summary>
    Hevc = 0,
}

/// <summary>What has to be there before pictures that wait can be read: a part of the system the person can add, or Trovolve opened again.</summary>
public enum SystemPart
{
    /// <summary>HEVC Video Extensions, from the Microsoft Store.</summary>
    HevcVideoExtensions,
    /// <summary>The Media Feature Pack, which a Windows sold without media features (N) needs before any extension.</summary>
    MediaFeaturePack,
    /// <summary>Nothing more: HEVC Video Extensions came while Trovolve ran, and Windows gives them only to programs opened since.</summary>
    TrovolveOpenedAgain,
}

/// <summary>
/// A picture that is whole, as far as can be told without decoding it, but that this device cannot read: it waits, known
/// only by its bytes and its details. Caught wherever an unreadable one is; the scan alone tells the two apart.
/// </summary>
public sealed class WaitingPictureException : UnreadableImageException
{
    /// <summary>A HEIC the system has no HEVC decoder for.</summary>
    /// <param name="missing">What has to be there first.</param>
    /// <param name="inner">The system's own error, where it tried.</param>
    public WaitingPictureException(SystemPart missing, Exception? inner = null) : base(ToAdd(missing), inner) { }

    /// <summary>
    /// Whether all it holds was looked through and nothing was found wrong. Left to the system's own reader it was not, and
    /// may be damaged for all Trovolve knows.
    /// </summary>
    public bool IsLookedThrough { get; init; }

    /// <summary>Whether it is an HDR photo, where it was looked through.</summary>
    public bool IsHdr { get; init; }

    /// <summary>Why it waits.</summary>
    public WaitingReason Reason => WaitingReason.Hevc;

    private static string ToAdd(SystemPart missing) => missing switch
    {
        SystemPart.MediaFeaturePack => "Add the Media Feature Pack in Windows Settings, then install HEVC Video Extensions from the Microsoft Store, to read photos from an iPhone.",
        SystemPart.TrovolveOpenedAgain => "Close Trovolve and open it again to read photos from an iPhone, now that HEVC Video Extensions are installed.",
        _ => "Install HEVC Video Extensions from the Microsoft Store to read photos from an iPhone.",
    };
}
