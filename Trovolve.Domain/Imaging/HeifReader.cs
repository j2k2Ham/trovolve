using Trovolve.Domain.Services;

namespace Trovolve.Domain.Imaging;

/// <summary>
/// Reads a HEIC photo itself, as an iPhone saves one, and leaves only the HEVC inside it to the system: the systems' own
/// HEIC readers give a photo pixels unlike its JPEG's, Windows' among them (docs/adr/0003).
/// </summary>
/// <param name="hevc">The system's HEVC decoder.</param>
public sealed class HeifReader(IHevcDecoder hevc)
{
    // The curves of an HDR picture (PQ and HLG), whose numbers mean other colours than a standard one's.
    private const int Pq = 16, Hlg = 18;
    // How much larger than asked for a decoder's picture may be: HEVC is coded in blocks of up to 64 pixels, each whole.
    private const int LargestStep = 64;

    /// <summary>Reads the photo a file holds: whole, the right way up and in standard colours.</summary>
    /// <param name="file">The file's bytes.</param>
    /// <param name="ct">Stops it between two tiles.</param>
    /// <returns>
    /// Nothing for a photo it does not read, which the system's own reader may: one that is not cut into tiles of eight bits
    /// (4:2:0), is cropped, transparent or HDR, or has colours Trovolve cannot convert.
    /// </returns>
    /// <exception cref="UnreadableImageException">The file is damaged or larger than any Trovolve reads, or the system could not decode what it holds.</exception>
    /// <exception cref="WaitingPictureException">The file is whole, and the system has no HEVC decoder yet.</exception>
    public DecodedPicture? Read(byte[] file, CancellationToken ct)
    {
        try
        {
            var heif = HeifFile.Read(file);
            var colour = heif.Colour;
            var conversion = YcbcrConversion.For(colour.Matrix, colour.IsFullRange);
            var toStandard = colour.Profile is not null ? ColourConversion.From(colour.Profile) : colour.Primaries == HeifColour.DisplayP3 ? ColourConversion.DisplayP3 : null;
            if (conversion is null || colour.Transfer is Pq or Hlg || (colour.Profile is not null && toStandard is null)) return null;
            var grid = heif.Grid(DecodedPicture.MaxEdge);
            if ((long)grid.Width * grid.Height * 3 > Array.MaxLength)
                throw new InvalidDataException($"The picture says it is {grid.Width:N0} × {grid.Height:N0} pixels, more than any Trovolve reads.");
            var picture = Drawn(grid, conversion, ct);
            return toStandard is null || toStandard.TryConvert(picture.Rgb, picture.Rgb) ? picture : null;
        }
        catch (InvalidDataException ex) { throw new UnreadableImageException(ex.Message, ex); }
        catch (NotSupportedException) { return null; }
    }

    // The photo put together from its tiles, each drawn where it belongs once the photo is turned.
    private DecodedPicture Drawn(HeifGrid grid, YcbcrConversion conversion, CancellationToken ct)
    {
        // Tiles wholly outside the photo are never decoded: a crafted file could ask for any number of them.
        var shown = grid.Tiles.Select((tile, i) => (Tile: tile, Left: i % grid.Across * grid.TileWidth, Top: i / grid.Across * grid.TileHeight))
            .Where(t => t.Left < grid.Width && t.Top < grid.Height).ToList();
        var coded = shown.Select(t => new HevcImage(t.Tile.Settings.ParameterSets, HeifFile.WithStartCodes(t.Tile), grid.TileWidth, grid.TileHeight));
        if (hevc.Missing is { } missing)
        {
            // Each taken from the file all the same: a damaged photo is unreadable whatever the person adds.
            foreach (var _ in coded) ct.ThrowIfCancellationRequested();
            throw new WaitingPictureException(missing);
        }
        var way = Way.Of(grid);
        // Made once the first tile has been decoded, so that a file that only claims to be enormous takes no memory.
        byte[]? rgb = null;
        var drawn = 0;
        foreach (var (place, tile) in shown.Zip(hevc.Decode(coded, ct)))
        {
            if (tile.Width < grid.TileWidth || tile.Height < grid.TileHeight) throw new InvalidDataException("A tile of the photo is smaller than the file says.");
            // Or a small photo could ask for thousands of enormous pictures.
            if (tile.Width >= grid.TileWidth + LargestStep || tile.Height >= grid.TileHeight + LargestStep) throw new InvalidDataException("A tile of the photo is far larger than the file says.");
            rgb ??= new byte[way.Width * way.Height * 3];
            Draw(tile, place.Left, place.Top, Math.Min(grid.TileWidth, grid.Width - place.Left), Math.Min(grid.TileHeight, grid.Height - place.Top), conversion, way, rgb);
            drawn++;
        }
        return rgb is not null && drawn == shown.Count ? new DecodedPicture(way.Width, way.Height, rgb) : throw new InvalidDataException("Not every tile of the photo could be decoded.");
    }

    private static void Draw(HevcPicture tile, int left, int top, int width, int height, YcbcrConversion conversion, Way way, byte[] rgb)
    {
        byte[] red = new byte[width], green = new byte[width], blue = new byte[width];
        int colourRow = (tile.Width + 1) / 2, across = (width + 1) / 2;
        for (var y = 0; y < height; y++)
        {
            conversion.Convert(tile.Luma.AsSpan(y * tile.Width, width), tile.Cb.AsSpan(y / 2 * colourRow, across), tile.Cr.AsSpan(y / 2 * colourRow, across), red, green, blue);
            var to = way.At(left, top + y);
            for (var x = 0; x < red.Length; x++, to += way.Right)
            {
                // The last first, so that one check of the array's end does for the three.
                rgb[to + 2] = blue[x];
                rgb[to + 1] = green[x];
                rgb[to] = red[x];
            }
        }
    }

    /// <summary>Where each pixel of a photo goes in the photo turned the right way up.</summary>
    /// <param name="Width">The width of the photo turned.</param>
    /// <param name="Height">Its height.</param>
    /// <param name="First">Where the photo's first pixel goes, in bytes from the start.</param>
    /// <param name="Right">How many bytes on the next pixel of its row goes.</param>
    /// <param name="Down">How many bytes on the next of its column goes.</param>
    private sealed record Way(int Width, int Height, int First, int Right, int Down)
    {
        /// <summary>Where one of its pixels goes.</summary>
        public int At(int x, int y) => First + x * Right + y * Down;

        /// <summary>What a photo's turns and mirrors, one after another, come to.</summary>
        public static Way Of(HeifGrid grid)
        {
            int width = grid.Width, height = grid.Height;
            (int X, int Y) first = (0, 0), right = (1, 0), down = (0, 1);
            foreach (var turn in grid.Turns)
            {
                (first, right, down) = turn switch
                {
                    HeifTurn.QuarterLeft => ((first.Y, width - 1 - first.X), (right.Y, -right.X), (down.Y, -down.X)),
                    HeifTurn.TopToBottom => ((first.X, height - 1 - first.Y), (right.X, -right.Y), (down.X, -down.Y)),
                    _ => ((width - 1 - first.X, first.Y), (-right.X, right.Y), (-down.X, down.Y)),
                };
                if (turn == HeifTurn.QuarterLeft) (width, height) = (height, width);
            }
            return new Way(width, height, Bytes(first), Bytes(right), Bytes(down));

            int Bytes((int X, int Y) steps) => (steps.Y * width + steps.X) * 3;
        }
    }
}
