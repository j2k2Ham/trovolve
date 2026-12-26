using ImageMagick;
using Trovolve.Domain.Imaging;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;
using Trovolve.Infrastructure.Imaging;

namespace Trovolve.Tests;

/// <summary>
/// Decodes pictures with Magick.NET, for the tests: it stands in for the system's decoder where there is none, as on
/// Linux, where the checks measure coverage, and is the yardstick the system's decoders are held to. No program ships it.
/// </summary>
/// <param name="displayP3">
/// The profile a HEIC is read with that carries none and only names Display P3's primaries, as libheif does not say so;
/// null leaves such a file's numbers as they are, and an HDR photo's too. Given one, it brings an HDR photo's light to a
/// standard one's by Trovolve's own <see cref="HdrConversion"/>, as libheif does not: the yardstick is then its pixels through the same curve.
/// </param>
/// <param name="trovolvesColours">
/// Whether Trovolve converts the colours in place of Magick.NET (<see cref="ColourConversion"/>), as it does on Windows: what
/// holds the conversion to the yardstick on every system.
/// </param>
internal sealed class MagickPictureDecoder(ColorProfile? displayP3 = null, bool trovolvesColours = false) : IPictureDecoder
{
    static MagickPictureDecoder()
    {
        // Files are decoded in parallel, one picture per thread; a crafted file claiming to be enormous or to hold endless
        // frames can only be unreadable.
        ResourceLimits.Thread = 1;
        ResourceLimits.Width = DecodedPicture.MaxEdge;
        ResourceLimits.Height = DecodedPicture.MaxEdge;
        ResourceLimits.ListLength = 16;
    }

    /// <summary>The analyzer the program uses, with Magick decoding: what the tests measure pictures with.</summary>
    public static PictureAnalyzer Analyzer { get; } = new(new MagickPictureDecoder());

    /// <inheritdoc />
    public IReadOnlyList<string> Names => ["Magick.NET"];

    /// <inheritdoc />
    public Task<DecodedPicture> DecodeAsync(byte[] picture, PictureFormat format, CancellationToken ct) => Task.Run(() =>
    {
        try
        {
            var settings = new MagickReadSettings { FrameIndex = 0, FrameCount = 1, Format = Enum.Parse<MagickFormat>(format.ToString()) };
            using var image = new MagickImage(picture, settings);
            image.AutoOrient();
            var named = displayP3 is not null && format == PictureFormat.Heic ? HeifFile.Read(picture).Colour : null;
            var toStandard = named is null ? null : HdrConversion.For(named);
            if (toStandard is null && named?.Primaries == HeifColour.DisplayP3 && image.GetColorProfile() is null) image.SetProfile(displayP3!);
            var profile = trovolvesColours ? image.GetColorProfile()?.ToByteArray() : null;
            if (profile is null && toStandard is null) _ = TryStandardize(image);
            // Let go of here: left to the garbage collector, they keep the whole picture in memory it does not know of.
            using var pixels = image.GetPixels();
            var rgb = pixels.ToByteArray(PixelMapping.RGB)!;
            toStandard?.Convert(rgb);
            if (profile is not null && ColourConversion.From(profile)?.TryConvert(rgb, rgb) != true) throw new UnreadableImageException("Its colour profile cannot be used.");
            return new DecodedPicture((int)image.Width, (int)image.Height, rgb);
        }
        catch (MagickException ex) { throw new UnreadableImageException(ex.Message, ex); }
    }, ct);

    // Standard colours, from the profile a picture carries: whether they were converted. One that cannot be used leaves
    // the picture as it is.
    private static bool TryStandardize(MagickImage image)
    {
        if (image.GetColorProfile() is null) return false;
        try
        {
            image.TransformColorSpace(ColorProfiles.SRGB);
            return true;
        }
        catch (MagickException)
        {
            return false;
        }
    }
}
