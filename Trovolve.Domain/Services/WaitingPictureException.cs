namespace Trovolve.Domain.Services;

/// <summary>Why a picture waits: what this device cannot read in it, for now or for good. Kept with its record by number.</summary>
public enum WaitingReason
{
    /// <summary>It is a HEIC, and the system has no HEVC decoder yet.</summary>
    Hevc = 0,
}

/// <summary>A part of the system pictures cannot be read without, which the person can add.</summary>
public enum SystemPart
{
    /// <summary>HEVC Video Extensions, from the Microsoft Store.</summary>
    HevcVideoExtensions,
    /// <summary>The Media Feature Pack, which a Windows sold without media features (N) needs before any extension.</summary>
    MediaFeaturePack,
}

/// <summary>
/// A picture that is whole, as far as can be told without decoding it, but that this device cannot read: it waits, known
/// only by its bytes and its details. Caught wherever an unreadable one is; the scan alone tells the two apart.
/// </summary>
public sealed class WaitingPictureException : UnreadableImageException
{
    /// <summary>A HEIC the system has no HEVC decoder for.</summary>
    /// <param name="missing">What the person has to add first.</param>
    /// <param name="inner">The system's own error, where it tried.</param>
    public WaitingPictureException(SystemPart missing, Exception? inner = null) : base(ToAdd(missing), inner) { }

    /// <summary>Why it waits.</summary>
    public WaitingReason Reason => WaitingReason.Hevc;

    private static string ToAdd(SystemPart missing) => missing == SystemPart.MediaFeaturePack
        ? "Add the Media Feature Pack in Windows Settings, then install HEVC Video Extensions from the Microsoft Store, to read photos from an iPhone."
        : "Install HEVC Video Extensions from the Microsoft Store to read photos from an iPhone.";
}
