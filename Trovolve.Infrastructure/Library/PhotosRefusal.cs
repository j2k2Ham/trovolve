namespace Trovolve.Infrastructure.Library;

/// <summary>What to say when an iPhone's photo library did not make a change: the person said no to iOS's own question, or something failed.</summary>
public static class PhotosRefusal
{
    /// <summary>iOS's code for a change the person said no to (PHPhotosError.userCancelled).</summary>
    public const long SaidNo = 3072;

    /// <summary>The error to throw, in words for the person.</summary>
    /// <param name="code">iOS's code for what happened, when it gave one.</param>
    /// <param name="words">What iOS says of it.</param>
    /// <param name="saidNo">What to say when the person said no.</param>
    /// <param name="failed">What to say otherwise, before iOS's own words.</param>
    public static IOException Of(long? code, string? words, string saidNo, string failed) =>
        new(code == SaidNo ? saidNo : words is null ? $"{failed}." : $"{failed}: {words}");
}
