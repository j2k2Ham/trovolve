using Trovolve.Domain.Services;

namespace Trovolve.Infrastructure.Imaging;

/// <summary>One of a phone's HEVC decoders, by what the phone says of it.</summary>
/// <param name="Name">What the phone calls it, which says nothing sure: Android's own has had two names.</param>
/// <param name="IsAlias">Whether it is only another name for one that is listed too.</param>
public sealed record HevcCodec(string Name, bool IsAlias)
{
    /// <summary>Whether it works in software alone, as Android's own does, and so alike on every phone.</summary>
    public bool IsSoftwareOnly { get; init; }

    /// <summary>Whether it works in the phone's hardware, as a maker's does. One may be neither: a maker's in software.</summary>
    public bool IsHardware { get; init; }

    /// <summary>Whether it lists both HEVC in ten bits (Main10) and handing them back whole (P010), and not made into eight.</summary>
    public bool TakesTenBits { get; init; }

    /// <summary>
    /// Whether it lists pictures so wide and so high, in pixels. Asked of both at once: one that lists 8,192 either way may
    /// not list as many both ways.
    /// </summary>
    public Func<int, int, bool> Lists { get; init; } = (_, _) => false;
}

/// <summary>What a codec hands back: a picture, that there are no more, or both.</summary>
/// <param name="Place">Which of those it was given the picture is, from nought.</param>
/// <param name="Picture">The picture, copied out of the codec's own memory; null for none.</param>
/// <param name="IsLast">Whether it has no more to hand back.</param>
public sealed record HevcCodecAnswer(int Place, HevcPicture? Picture, bool IsLast);

/// <summary>A phone's HEVC decoders as they are, Android's MediaCodec: what is done with them is <see cref="CodecHevcDecoder"/>'s to decide.</summary>
public interface IHevcCodecs
{
    /// <summary>Every HEVC decoder the phone lists, in its own order.</summary>
    IReadOnlyList<HevcCodec> Listed { get; }

    /// <summary>Starts a decoder on the pictures of one file.</summary>
    /// <param name="codec">Which.</param>
    /// <param name="first">
    /// The first picture, whose size it is to be ready for, whose <see cref="HevcImage.ParameterSets"/> it is told, and whose
    /// <see cref="HevcImage.Samples"/> say what it is asked to hand back: ten bits as they are, never as eight, which each maker makes of them its own way.
    /// </param>
    /// <param name="largest">The bytes of the largest picture it will be given.</param>
    /// <exception cref="FailedDecoderException">It would not start.</exception>
    IHevcCodecRun Start(HevcCodec codec, HevcImage first, int largest);
}

/// <summary>
/// A decoder at work on the pictures of one file. Let go of, it is given up whole, whatever it was doing, and nothing may be
/// asked of it again: its memory has gone with it, and touching that would end the app (docs/adr/0003).
/// </summary>
public interface IHevcCodecRun : IDisposable
{
    /// <summary>Gives it a coded picture, if it has room for one now.</summary>
    /// <param name="coded">The picture's bytes, each part after a start code.</param>
    /// <param name="place">Which picture it is, from nought.</param>
    /// <exception cref="FailedDecoderException">It failed.</exception>
    bool TryGive(byte[] coded, int place);

    /// <summary>Tells it that no more come, so that it hands back what it keeps, if it has room to be told now.</summary>
    /// <exception cref="FailedDecoderException">It failed.</exception>
    bool TryEnd();

    /// <summary>Takes what it has ready, waiting no longer than this for it; null for nothing yet.</summary>
    /// <param name="wait">The longest wait.</param>
    /// <exception cref="FailedDecoderException">It failed.</exception>
    HevcCodecAnswer? Take(TimeSpan wait);
}
