using System.Numerics;
using System.Runtime.InteropServices;
using Trovolve.Domain.Services;

namespace Trovolve.Domain.Imaging;

/// <summary>
/// Reads a HEIC photo itself, as iPhones, other phones and cameras save one, and leaves only the HEVC inside it to the system: the systems' own
/// HEIC readers give a photo pixels unlike its JPEG's, Windows' among them (docs/adr/0003).
/// </summary>
/// <param name="hevc">The system's HEVC decoder.</param>
public sealed class HeifReader(IHevcDecoder hevc)
{
    /// <summary>What is said of an HDR photo saved in a way that is not read here.</summary>
    public const string HdrIsNotRead = "It is an HDR photo (PQ or HLG) saved in a way Trovolve cannot read.";

    // How much larger than asked for a decoder's picture may be: HEVC is coded in blocks of up to 64 pixels, each whole.
    private const int LargestStep = 64;

    /// <summary>Reads the photo a file holds: whole, the right way up and in standard colours.</summary>
    /// <param name="file">The file's bytes.</param>
    /// <param name="ct">Stops it between two tiles.</param>
    /// <returns>
    /// Nothing for a photo it does not read, which the system's own reader may: one made of other pictures (but for tiles),
    /// transparent, not of eight or ten bits, of a kind or size the system's decoder does not take, or in colours Trovolve cannot convert.
    /// </returns>
    /// <exception cref="UnreadableImageException">
    /// The file is damaged or larger than any Trovolve reads, or the system could not decode what it holds. Or it is an HDR
    /// photo it does not read (<see cref="HdrIsNotRead"/>), which is not left to the system: each makes its own of one.
    /// </exception>
    /// <exception cref="FailedDecoderException">The system's decoder failed on it, and may not another time.</exception>
    /// <exception cref="WaitingPictureException">The file is whole, and the system has no HEVC decoder yet.</exception>
    public DecodedPicture? Read(byte[] file, CancellationToken ct)
    {
        try
        {
            var heif = HeifFile.Read(file);
            return heif.Colour.IsHdr ? Hdr(heif, ct) ?? throw new UnreadableImageException(HdrIsNotRead) : Standard(heif, ct);
        }
        catch (InvalidDataException ex) { throw new UnreadableImageException(ex.Message, ex); }
        // A file that says too little of its photo here to know its colours.
        catch (NotSupportedException) { return null; }
    }

    private DecodedPicture? Standard(HeifFile heif, CancellationToken ct)
    {
        var colour = heif.Colour;
        var toStandard = colour.Profile is not null ? ColourConversion.From(colour.Profile) : colour.Primaries == HeifColour.DisplayP3 ? ColourConversion.DisplayP3 : null;
        if (colour.Profile is not null && toStandard is null) return null;
        return InItsNumbers(heif, ct) is { } picture && (toStandard is null || toStandard.TryConvert(picture.Rgb, ct)) ? picture : null;
    }

    private DecodedPicture? Hdr(HeifFile heif, CancellationToken ct)
    {
        if (HdrConversion.For(heif.Colour) is not { } toStandard || InItsNumbers(heif, ct) is not { } picture) return null;
        toStandard.Convert(picture.Rgb, ct);
        return picture;
    }

    // The photo in red, green and blue as the file has them, whatever colours it means by them. Nothing for one made in a way that is not read here.
    private DecodedPicture? InItsNumbers(HeifFile heif, CancellationToken ct)
    {
        HeifGrid grid;
        try { grid = heif.Grid(DecodedPicture.MaxEdge); }
        catch (NotSupportedException) { return null; }
        if (!hevc.Takes(grid.Samples, grid.TileWidth, grid.TileHeight)) return null;
        if (YcbcrConversion.For(heif.Colour.Matrix, heif.Colour.IsFullRange, grid.Samples.Bits) is not { } conversion) return null;
        if ((long)grid.Width * grid.Height * 3 > Array.MaxLength)
            throw new InvalidDataException($"The picture says it is {grid.Width:N0} × {grid.Height:N0} pixels, more than any Trovolve reads.");
        return Drawn(grid, conversion, heif.Colour.IsHdr, ct);
    }

    // The photo put together from its tiles, each drawn where it belongs once the photo is cropped and turned.
    private DecodedPicture Drawn(HeifGrid grid, YcbcrConversion conversion, bool isHdr, CancellationToken ct)
    {
        var way = Way.Of(grid);
        // Tiles wholly outside what is shown are never decoded: a crafted file could ask for any number of them.
        var shown = grid.Tiles.Select((tile, i) => (Tile: tile, Place: Place(i % grid.Across * grid.TileWidth, i / grid.Across * grid.TileHeight)))
            .Where(t => t.Place.Left < way.Shown.Right && t.Place.Top < way.Shown.Bottom && t.Place.Right > way.Shown.Left && t.Place.Bottom > way.Shown.Top).ToList();
        var coded = shown.Select(t => new HevcImage(t.Tile.Settings.ParameterSets, HeifFile.WithStartCodes(t.Tile), grid.TileWidth, grid.TileHeight, grid.Samples));
        if (hevc.Missing is { } missing)
        {
            // Each taken from the file all the same: a damaged photo is unreadable whatever the person adds.
            foreach (var _ in coded) ct.ThrowIfCancellationRequested();
            throw new WaitingPictureException(missing) { IsLookedThrough = true, IsHdr = isHdr };
        }
        // Made once the first tile has been decoded, so that a file that only claims to be enormous takes no memory.
        byte[]? rgb = null;
        var drawn = 0;
        foreach (var ((_, place), tile) in shown.Zip(hevc.Decode(coded, ct)))
        {
            if (tile.Samples != grid.Samples) throw new InvalidDataException("A tile of the photo is not coded as the file says.");
            if (tile.Width < grid.TileWidth || tile.Height < grid.TileHeight) throw new InvalidDataException("A tile of the photo is smaller than the file says.");
            // Or a small photo could ask for thousands of enormous pictures.
            if (tile.Width >= grid.TileWidth + LargestStep || tile.Height >= grid.TileHeight + LargestStep) throw new InvalidDataException("A tile of the photo is far larger than the file says.");
            rgb ??= new byte[way.Width * way.Height * 3];
            if (tile.Samples.Bytes == 1) Draw<byte>(tile, tile.Luma, tile.Cb, tile.Cr, place, conversion, way, rgb);
            else Draw(tile, Numbers(tile.Luma), Numbers(tile.Cb), Numbers(tile.Cr), place, conversion, way, rgb);
            drawn++;
        }
        return rgb is not null && drawn == shown.Count ? new DecodedPicture(way.Width, way.Height, rgb) : throw new InvalidDataException("Not every tile of the photo could be decoded.");

        Area Place(int left, int top) => new(left, top, left + grid.TileWidth, top + grid.TileHeight);

        static ReadOnlySpan<ushort> Numbers(byte[] plane) => MemoryMarshal.Cast<byte, ushort>(plane);
    }

    // What is shown of a tile, whose first pixel is this one of the photo's.
    private static void Draw<T>(HevcPicture tile, ReadOnlySpan<T> luma, ReadOnlySpan<T> cb, ReadOnlySpan<T> cr, Area place, YcbcrConversion conversion, Way way, byte[] rgb)
        where T : unmanaged, IBinaryInteger<T>
    {
        int from = Math.Max(way.Shown.Left - place.Left, 0), to = Math.Min(place.Right, way.Shown.Right) - place.Left;
        int above = Math.Max(way.Shown.Top - place.Top, 0), below = Math.Min(place.Bottom, way.Shown.Bottom) - place.Top;
        // From an even pixel, the first of the two that share a colour.
        int start = from & ~1, width = to - start;
        byte[] red = new byte[width], green = new byte[width], blue = new byte[width];
        var paired = tile.Samples.Chroma != ChromaSampling.EachPixel;
        int colourRow = tile.Samples.Across(tile.Width), colourStart = paired ? start / 2 : start, colours = tile.Samples.Across(width);
        for (var y = above; y < below; y++)
        {
            var row = (tile.Samples.Chroma == ChromaSampling.TwoByTwo ? y / 2 : y) * colourRow + colourStart;
            conversion.Convert(luma.Slice(y * tile.Width + start, width), cb.Slice(row, colours), cr.Slice(row, colours), red, green, blue, paired);
            var at = way.At(place.Left + from, place.Top + y);
            // A crop between two pixels that share a colour leaves out the first of them.
            Put(red.AsSpan(from - start), green.AsSpan(from - start), blue.AsSpan(from - start), rgb, at, way.Right);
        }
    }

    // A row of pixels, each so many bytes on from the one before.
    private static void Put(ReadOnlySpan<byte> red, ReadOnlySpan<byte> green, ReadOnlySpan<byte> blue, byte[] rgb, int at, int step)
    {
        // Said to be as long as each other, so that .NET need not check each pixel of all three.
        green = green[..red.Length];
        blue = blue[..red.Length];
        for (var x = 0; x < red.Length; x++, at += step)
        {
            // The last first, so that one check of the array's end does for the three.
            rgb[at + 2] = blue[x];
            rgb[at + 1] = green[x];
            rgb[at] = red[x];
        }
    }

    /// <summary>Part of a photo, in pixels: the first shown and the first past it, each way.</summary>
    private readonly record struct Area(int Left, int Top, int Right, int Bottom);

    /// <summary>Where each pixel of a photo goes in the photo cropped and turned the right way up.</summary>
    /// <param name="Width">The width of the photo as shown.</param>
    /// <param name="Height">Its height.</param>
    /// <param name="First">Where the photo's first pixel goes, in bytes from the start; before it, for one cropped away.</param>
    /// <param name="Right">How many bytes on the next pixel of its row goes.</param>
    /// <param name="Down">How many bytes on the next of its column goes.</param>
    /// <param name="Shown">What is shown of the photo, as it was before any change.</param>
    private sealed record Way(int Width, int Height, int First, int Right, int Down, Area Shown)
    {
        /// <summary>Where one of its pixels goes.</summary>
        public int At(int x, int y) => First + x * Right + y * Down;

        /// <summary>What a photo's crops, turns and mirrors, one after another, come to.</summary>
        public static Way Of(HeifGrid grid)
        {
            int width = grid.Width, height = grid.Height;
            (int X, int Y) first = (0, 0), right = (1, 0), down = (0, 1);
            foreach (var change in grid.Changes)
            {
                if (change.Crop is { } crop)
                {
                    var across = HeifCrop.Along(width, crop.Width, crop.Across);
                    var along = HeifCrop.Along(height, crop.Height, crop.Down);
                    first = (first.X - across.First, first.Y - along.First);
                    (width, height) = (across.Count, along.Count);
                    continue;
                }
                (first, right, down) = change.Kind switch
                {
                    HeifChangeKind.QuarterLeft => ((first.Y, width - 1 - first.X), (right.Y, -right.X), (down.Y, -down.X)),
                    HeifChangeKind.TopToBottom => ((first.X, height - 1 - first.Y), (right.X, -right.Y), (down.X, -down.Y)),
                    _ => ((width - 1 - first.X, first.Y), (-right.X, right.Y), (-down.X, down.Y)),
                };
                if (change.Kind == HeifChangeKind.QuarterLeft) (width, height) = (height, width);
            }
            // The two corners of what is shown, back where they were in the photo.
            var (one, other) = (Before(0, 0), Before(width - 1, height - 1));
            var shown = new Area(Math.Min(one.X, other.X), Math.Min(one.Y, other.Y), Math.Max(one.X, other.X) + 1, Math.Max(one.Y, other.Y) + 1);
            return new Way(width, height, Bytes(first), Bytes(right), Bytes(down), shown);

            int Bytes((int X, int Y) steps) => (steps.Y * width + steps.X) * 3;

            (int X, int Y) Before(int x, int y)
                => (right.X * (x - first.X) + right.Y * (y - first.Y), down.X * (x - first.X) + down.Y * (y - first.Y));
        }
    }
}
