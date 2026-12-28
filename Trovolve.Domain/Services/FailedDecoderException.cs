namespace Trovolve.Domain.Services;

/// <summary>
/// A picture the system's own decoder failed on or gave no answer for, which may say more of the decoder than of the picture:
/// another try, or another way of reading it, may do better. Caught wherever an unreadable one is.
/// </summary>
public sealed class FailedDecoderException : UnreadableImageException
{
    /// <summary>A picture the decoder failed on, for the reason given.</summary>
    /// <param name="message">What went wrong, in words the person can read.</param>
    /// <param name="inner">The decoder's own error, where it gave one.</param>
    public FailedDecoderException(string message, Exception? inner = null) : base(message, inner) { }
}
