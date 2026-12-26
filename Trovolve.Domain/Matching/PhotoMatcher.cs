using Trovolve.Domain.ValueObjects;
using System.Numerics;
using System.Runtime.InteropServices;
using Trovolve.Domain.Entities;
using Trovolve.Domain.Services;

namespace Trovolve.Domain.Matching;

/// <summary>
/// Decides whether two photos that are not identical files are the same shot, merely alike, or unrelated.
/// A perceptual hash only nominates a pair; the pair is then checked directly.
/// </summary>
public static class PhotoMatcher
{
    // No two systems' decoders give a photo exactly the same colours, so the measures leave out what a decoder moves: each
    // picture's own brightness and contrast (docs/adr/0002). The limits were set on 2,164 photos of an iPhone library whose
    // pairs were known (issue 55):
    //   - An iPhone's HEIC and the JPEG made from it differed by at most 0.33 grey levels of luma.
    //   - Burst frames (different shots tens of milliseconds apart) often had identical hashes and differed by as little
    //     as 0.19, so pixels alone cannot tell a burst frame from a copy. Capture time can: frames were at least 44 ms
    //     apart, copies of one shot at most 1 ms.

    /// <summary>Perceptual hashes further apart than this (of 64 bits) are not compared at all.</summary>
    public const int CandidateBits = 8;

    /// <summary>Largest relative difference in width:height for one picture to be a copy of the other.</summary>
    public const double AspectTolerance = 0.02;

    /// <summary><see cref="GradientDifference"/> up to which two photos are shown together as similar shots.</summary>
    public const double SimilarDifference = 2.0;

    /// <summary>
    /// <see cref="LumaDifference"/> up to which two photos are the same picture when both record one capture time to a part
    /// of a second, or only one records it so closely or at all.
    /// </summary>
    public const double SameDifference = 0.5;

    /// <summary>
    /// <see cref="LumaDifference"/> up to which two photos are the same picture when neither records a capture time, or
    /// both record the same whole second, which two frames of a burst can share. About the closest pair of burst frames
    /// measured, because the pixels are then the only evidence.
    /// </summary>
    public const double UnconfirmedSameDifference = 0.2;

    // Three kinds of picture the measures alone would wrongly call copies are only similar shots. The limits lie well clear
    // of the photos above, where a copy kept at least 94% of its original's colour, the plainest photo had a contrast of 6.9,
    // and one photo through two decoders was at most 0.8 levels lighter or darker.

    // A picture with less than this share of the other's colour is a black-and-white version of it, not a copy.
    private const double SameColourShare = 0.5;

    // Colour that varies by less than this, in levels, is a decoder's rounding in a grey picture.
    private const double HardlyColoured = 2;

    // Under this contrast, in grey levels, a picture is nearly blank: how bright it is is then all there is to it.
    private const double NearlyBlank = 5;

    // Average difference, in grey levels, up to which two nearly blank pictures are as bright as each other.
    private const double SameBrightness = 1;

    private const int Edge = ImageFingerprint.SignatureEdge;

    // Each cell of the grid but the last has a neighbour across, and one down.
    private const int Steps = 2 * Edge * (Edge - 1);

    // Contrast below this is none: dividing by it would make a flat picture's rounding look like detail.
    private const double NoContrast = 1e-6;

    /// <summary>How two photos compared.</summary>
    /// <param name="Kind">The same shot, or only alike.</param>
    /// <param name="HashDistance">Bits by which their perceptual hashes differ.</param>
    /// <param name="Difference">Their <see cref="LumaDifference"/>, in grey levels.</param>
    public sealed record Verdict(MatchKind Kind, int HashDistance, double Difference);

    /// <summary>Bits by which two perceptual hashes differ (0-64).</summary>
    public static int HashDistance(ulong a, ulong b) => BitOperations.PopCount(a ^ b);

    /// <summary>Reads a perceptual hash written as 16 hex characters; false for anything else.</summary>
    public static bool TryParseHash(string? hex, out ulong hash)
        => ulong.TryParse(hex, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out hash)
           && hex!.Length == 16;

    /// <summary>How two photos compare; null when they are unrelated, or cannot be compared, as two read by different decoders cannot.</summary>
    public static Verdict? Compare(Photo a, Photo b)
    {
        if (!a.ReadAlike(b)) return null;
        if (a.Signature?.Length != Edge * Edge * 3 || b.Signature?.Length != Edge * Edge * 3) return null;
        if (!TryParseHash(a.PerceptualHash, out var ha) || !TryParseHash(b.PerceptualHash, out var hb)) return null;
        var bits = HashDistance(ha, hb);
        if (bits > CandidateBits) return null;
        if (!HaveOneShape(a, b)) return null;

        // Where the edges are says whether the two look alike at all; brightness then says whether they are one capture.
        if (GradientDifference(a.Signature, b.Signature) > SimilarDifference) return null;
        var difference = LumaDifference(a.Signature, b.Signature);

        return new Verdict(IsSameShot(a, b, difference) ? MatchKind.SamePicture : MatchKind.Similar, bits, difference);
    }

    /// <summary>
    /// Whether a JPEG was made from a HEIC this device cannot read, by what the two files say of themselves: they are of one
    /// capture, and neither was edited since. Where nothing would show an edit, they are not said to match.
    /// </summary>
    /// <param name="waiting">The HEIC; false for a photo that does not wait, whose pixels decide.</param>
    /// <param name="jpeg">The JPEG.</param>
    public static bool IsMadeFrom(Photo waiting, Photo jpeg)
    {
        if (waiting.Waiting != WaitingReason.Hevc || jpeg.Format != "JPEG") return false;
        if (waiting.Details is not { WouldShowAnEdit: true } details || details != jpeg.Details) return false;
        // An ordinary copy of an HDR photo is one only if its pixels say so (Jamie, 2026-12-22).
        if (waiting.IsHdr) return false;
        // Neither a new name nor a crop has to change what a file says of itself.
        if (PhotoNaming.IsEditedRender(waiting.FileName) != PhotoNaming.IsEditedRender(jpeg.FileName) || !HaveOneShape(waiting, jpeg)) return false;
        // A HEIC smaller than the JPEG is not what it was made from, and is not the one to keep.
        if ((long)waiting.Width * waiting.Height < (long)jpeg.Width * jpeg.Height) return false;
        return details.PhotoIdentifier is not null || AreOfOneMoment(waiting.TakenOn, jpeg.TakenOn);
    }

    // Two frames of a burst can share a whole second, but no part of one.
    private static bool AreOfOneMoment(DateTime? a, DateTime? b) => a is { } taken && taken == b && taken.Ticks % TimeSpan.TicksPerSecond != 0;

    // A different shape means a crop or another frame, not a copy.
    private static bool HaveOneShape(Photo a, Photo b)
    {
        if (a.Width <= 0 || a.Height <= 0 || b.Width <= 0 || b.Height <= 0) return false;
        double ra = (double)a.Width / a.Height, rb = (double)b.Width / b.Height;
        return Math.Abs(ra - rb) / Math.Max(ra, rb) <= AspectTolerance;
    }

    private static bool IsSameShot(Photo a, Photo b, double difference)
    {
        // An edited version is the owner's work, not a redundant copy, however alike it looks.
        if (PhotoNaming.IsEditedRender(a.FileName) != PhotoNaming.IsEditedRender(b.FileName)) return false;

        if (OnlyOneIsColoured(a.Signature, b.Signature) || AreBlanksOfOtherBrightness(a.Signature, b.Signature)) return false;

        // Burst frames look the same at this scale but were taken at different moments.
        if (a.TakenOn is { } ta && b.TakenOn is { } tb)
        {
            // A camera that records no part of a second gives several frames one time, so the pixels must agree more closely.
            if (ta.Millisecond == 0 && tb.Millisecond == 0) return ta == tb && difference <= UnconfirmedSameDifference;
            return (ta - tb).Duration() <= CaptureTolerance(ta, tb) && difference <= SameDifference;
        }

        // One copy lost its capture time, as happens when a picture is shared or re-saved: nothing contradicts the match.
        if (a.TakenOn.HasValue != b.TakenOn.HasValue) return difference <= SameDifference;

        return difference <= UnconfirmedSameDifference;
    }

    // Sub-second times are compared closely (an edit can shift the stamp by a millisecond; burst frames
    // are tens of milliseconds apart). A copy that lost its sub-second part is allowed the whole second.
    private static TimeSpan CaptureTolerance(DateTime a, DateTime b)
        => a.Millisecond != 0 && b.Millisecond != 0 ? TimeSpan.FromMilliseconds(10) : TimeSpan.FromSeconds(1);

    private static bool OnlyOneIsColoured(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
    {
        double x = Colourfulness(a), y = Colourfulness(b);
        return Math.Max(x, y) >= HardlyColoured && Math.Min(x, y) < SameColourShare * Math.Max(x, y);
    }

    // How much red and blue vary against green over the picture, in levels. An even tint counts for nothing, as a decoder
    // can give one.
    private static double Colourfulness(ReadOnlySpan<byte> rgb)
    {
        double red = 0, blue = 0, squares = 0;
        for (int i = 0; i < rgb.Length; i += 3)
        {
            int r = rgb[i] - rgb[i + 1], b = rgb[i + 2] - rgb[i + 1];
            red += r;
            blue += b;
            squares += r * r + b * b;
        }
        const double cells = Edge * Edge;
        return Math.Sqrt((squares - (red * red + blue * blue) / cells) / cells);
    }

    // Taking out the brightness of a black frame and a white one leaves only their noise, so blanks are compared as they are.
    private static bool AreBlanksOfOtherBrightness(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
    {
        Span<double> x = stackalloc double[Edge * Edge], y = stackalloc double[Edge * Edge];
        ImageFingerprint.Luma(a, x);
        ImageFingerprint.Luma(b, y);
        if (Math.Min(MeanAndContrast(x).Contrast, MeanAndContrast(y).Contrast) >= NearlyBlank) return false;
        double apart = 0;
        for (int i = 0; i < x.Length; i++) apart += Math.Abs(x[i] - y[i]);
        // A shade over the limit, so that a difference of exactly one level is not lost to rounding.
        return apart / x.Length > SameBrightness + NoContrast;
    }

    /// <summary>
    /// How far apart the brightness of two pictures' cells is, in grey levels, once each picture's own brightness and
    /// contrast are taken out: an even shift of colour or a change of contrast counts for nothing.
    /// </summary>
    /// <param name="a">One picture's signature, the whole 32 by 32 grid.</param>
    /// <param name="b">The other's, as large.</param>
    public static double LumaDifference(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
    {
        Span<double> x = stackalloc double[Edge * Edge], y = stackalloc double[Edge * Edge];
        ImageFingerprint.Luma(a, x);
        ImageFingerprint.Luma(b, y);
        return Difference(x, y);
    }

    /// <summary>
    /// How far apart the edges of two pictures are, in grey levels: the steps in brightness from each cell to the next,
    /// across and down, compared as <see cref="LumaDifference"/> compares the cells.
    /// </summary>
    /// <param name="a">One picture's signature, the whole 32 by 32 grid.</param>
    /// <param name="b">The other's, as large.</param>
    public static double GradientDifference(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
    {
        Span<double> x = stackalloc double[Steps], y = stackalloc double[Steps];
        Gradient(a, x);
        Gradient(b, y);
        return Difference(x, y);
    }

    private static void Gradient(ReadOnlySpan<byte> rgb, Span<double> steps)
    {
        Span<double> luma = stackalloc double[Edge * Edge];
        ImageFingerprint.Luma(rgb, luma);
        int at = 0;
        for (int y = 0; y < Edge; y++)
            for (int x = 1; x < Edge; x++) steps[at++] = luma[y * Edge + x] - luma[y * Edge + x - 1];
        for (int i = Edge; i < luma.Length; i++) steps[at++] = luma[i] - luma[i - Edge];
    }

    // Each picture's values as so many of its own contrasts from its own mean; the difference is given back in grey
    // levels at the contrast of the two together. With no contrast in one of them only the means are left to compare.
    // Several values at a time, as a large library has many pairs to compare: both counts of values divide by any width.
    private static double Difference(ReadOnlySpan<double> x, ReadOnlySpan<double> y)
    {
        var (meanX, contrastX) = MeanAndContrast(x);
        var (meanY, contrastY) = MeanAndContrast(y);
        if (Math.Min(contrastX, contrastY) < NoContrast) return Math.Abs(meanX - meanY);
        var xs = MemoryMarshal.Cast<double, Vector<double>>(x);
        var ys = MemoryMarshal.Cast<double, Vector<double>>(y);
        var total = Vector<double>.Zero;
        for (int i = 0; i < xs.Length; i++)
            total += Vector.Abs((xs[i] - new Vector<double>(meanX)) * (1 / contrastX) - (ys[i] - new Vector<double>(meanY)) * (1 / contrastY));
        return Vector.Sum(total) / x.Length * (contrastX + contrastY) / 2;
    }

    // The mean, and the standard deviation about it.
    private static (double Mean, double Contrast) MeanAndContrast(ReadOnlySpan<double> values)
    {
        var parts = MemoryMarshal.Cast<double, Vector<double>>(values);
        Vector<double> sum = Vector<double>.Zero, squares = Vector<double>.Zero;
        foreach (var part in parts) sum += part;
        var mean = Vector.Sum(sum) / values.Length;
        foreach (var part in parts)
        {
            var apart = part - new Vector<double>(mean);
            squares += apart * apart;
        }
        return (mean, Math.Sqrt(Vector.Sum(squares) / values.Length));
    }
}
