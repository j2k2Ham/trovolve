using System.Runtime.InteropServices;

namespace Trovolve.Domain.Services;

/// <summary>How many pixels share one colour, numbered as HEVC numbers it.</summary>
public enum ChromaSampling
{
    /// <summary>Each two by two (4:2:0), as phones save photos.</summary>
    TwoByTwo = 1,
    /// <summary>Each two side by side (4:2:2), as most cameras do.</summary>
    TwoAcross = 2,
    /// <summary>None: each pixel has its own (4:4:4).</summary>
    EachPixel = 3,
}

/// <summary>What the numbers of a picture coded in HEVC are.</summary>
/// <param name="Chroma">How many pixels share one colour.</param>
/// <param name="Bits">How many bits each number has: 8, or 10 as cameras save.</param>
public readonly record struct HevcSamples(ChromaSampling Chroma, int Bits)
{
    /// <summary>An iPhone's: eight bits, and a colour for each two by two pixels.</summary>
    public static HevcSamples Usual { get; } = new(ChromaSampling.TwoByTwo, 8);

    /// <summary>How many bytes each number takes in memory.</summary>
    public int Bytes => Bits > 8 ? 2 : 1;

    /// <summary>How many colours a row of so many pixels has.</summary>
    public int Across(int width) => Chroma == ChromaSampling.EachPixel ? width : (width + 1) / 2;

    /// <summary>How many rows of colours so many rows of pixels have.</summary>
    public int Down(int height) => Chroma == ChromaSampling.TwoByTwo ? (height + 1) / 2 : height;
}

/// <summary>One picture coded in HEVC, as a HEIC holds each tile of a photo.</summary>
/// <param name="ParameterSets">What a decoder has to be told before the picture, each part after a start code (0, 0, 0, 1).</param>
/// <param name="Picture">The coded picture, each part after a start code too.</param>
/// <param name="Width">The width the file gives it, in pixels.</param>
/// <param name="Height">The height the file gives it.</param>
/// <param name="Samples">What its numbers are, which the decoder is to hand back as they are.</param>
public sealed record HevcImage(byte[] ParameterSets, byte[] Picture, int Width, int Height, HevcSamples Samples);

/// <summary>One of a picture's three planes as a phone's codec keeps it: its numbers in rows, with others between them perhaps.</summary>
/// <param name="bytes">The plane, from its first number.</param>
/// <param name="row">How many bytes on the next row starts.</param>
/// <param name="step">How many bytes on the next number of a row is: more than one takes where two planes lie in each other.</param>
public readonly ref struct HevcPlane(ReadOnlySpan<byte> bytes, int row, int step)
{
    /// <summary>The plane, from its first number.</summary>
    public ReadOnlySpan<byte> Bytes { get; } = bytes;

    /// <summary>How many bytes on the next row starts.</summary>
    public int Row { get; } = row;

    /// <summary>How many bytes on the next number of a row is.</summary>
    public int Step { get; } = step;

    /// <summary>The plane from a number further in and further down, or nothing of it past its end.</summary>
    /// <param name="left">How many numbers in.</param>
    /// <param name="top">How many rows down.</param>
    public HevcPlane From(int left, int top) => new(Bytes[(int)Math.Min((long)top * Row + (long)left * Step, Bytes.Length)..], Row, Step);
}

/// <summary>
/// A picture as an HEVC decoder hands it back, before it has red, green and blue: how bright each pixel is, and two numbers
/// for each colour, row by row with nothing between the rows. A number of more than eight bits takes two bytes, the lower
/// first.
/// </summary>
/// <param name="Width">Its width: the one asked for, or more where the decoder works in larger steps.</param>
/// <param name="Height">Its height, as the width.</param>
/// <param name="Luma">The brightness: <paramref name="Width"/> × <paramref name="Height"/> numbers.</param>
/// <param name="Cb">How blue: as many as <paramref name="Samples"/> says.</param>
/// <param name="Cr">How red: as many as <paramref name="Cb"/>.</param>
/// <param name="Samples">What the numbers are.</param>
public sealed record HevcPicture(int Width, int Height, byte[] Luma, byte[] Cb, byte[] Cr, HevcSamples Samples)
{
    // Systems keep ten bits at the top of sixteen.
    private const int Below = 6;

    /// <summary>
    /// A picture as systems keep one in two parts (NV12, or P010 in ten bits): every row of brightness, then every row of
    /// colours, the two numbers of each side by side.
    /// </summary>
    /// <param name="width">The picture's width.</param>
    /// <param name="height">Its height.</param>
    /// <param name="kind">What its numbers are.</param>
    /// <param name="bytes">The rows, all of one length, which may be longer than the picture is wide.</param>
    /// <param name="row">How many bytes long the decoder says a row is; believed only where that can be. It tells rows below the picture from longer ones.</param>
    /// <exception cref="FailedDecoderException">There are fewer than the picture has.</exception>
    public static HevcPicture FromPlanes(int width, int height, HevcSamples kind, ReadOnlySpan<byte> bytes, int row = 0)
    {
        int across = kind.Across(width), down = kind.Down(height), least = Math.Max(width, across * 2) * kind.Bytes;
        if (row < least || (long)row * (height + down) > bytes.Length) row = bytes.Length / Math.Max(1, height + down);
        if (width <= 0 || height <= 0 || row < least) throw TooFew();
        var rows = bytes.Length / row;
        var above = kind.Chroma == ChromaSampling.TwoByTwo ? rows * 2 / 3 : rows / 2;
        var picture = Empty(width, height, kind);
        for (var y = 0; y < height; y++) picture.Take(bytes.Slice(y * row, row), picture.Luma, y * width, width, first: 0, step: 1);
        for (var y = 0; y < down; y++)
        {
            var both = bytes.Slice((above + y) * row, row);
            picture.Take(both, picture.Cb, y * across, across, first: 0, step: 2);
            picture.Take(both, picture.Cr, y * across, across, first: 1, step: 2);
        }
        return picture;
    }

    /// <summary>
    /// A picture as Windows keeps one whose every row has colours, each beside the pixels it is of: two pixels with the one
    /// they share (YUY2, or Y210 in ten bits), or each pixel with its own (AYUV, or Y410).
    /// </summary>
    /// <param name="width">The picture's width.</param>
    /// <param name="height">Its height.</param>
    /// <param name="kind">What its numbers are: a colour for each two pixels side by side, or for each one.</param>
    /// <param name="bytes">The rows, all of one length, which may be longer than the picture is wide.</param>
    /// <param name="row">How many bytes long the decoder says a row is; believed only where that can be.</param>
    /// <exception cref="FailedDecoderException">There are fewer than the picture has.</exception>
    public static HevcPicture FromPacked(int width, int height, HevcSamples kind, ReadOnlySpan<byte> bytes, int row = 0)
    {
        var shared = kind.Chroma == ChromaSampling.TwoAcross;
        int across = kind.Across(width), least = across * (shared ? 4 * kind.Bytes : 4);
        if (row < least || (long)row * height > bytes.Length) row = bytes.Length / Math.Max(1, height);
        if (width <= 0 || height <= 0 || row < least) throw TooFew();
        var picture = Empty(width, height, kind);
        for (var y = 0; y < height; y++)
        {
            var from = bytes.Slice(y * row, row);
            if (shared)
            {
                picture.Take(from, picture.Luma, y * width, width, first: 0, step: 2);
                picture.Take(from, picture.Cb, y * across, across, first: 1, step: 4);
                picture.Take(from, picture.Cr, y * across, across, first: 3, step: 4);
            }
            else if (kind.Bytes == 1)
            {
                picture.Take(from, picture.Cr, y * width, width, first: 0, step: 4);
                picture.Take(from, picture.Cb, y * width, width, first: 1, step: 4);
                picture.Take(from, picture.Luma, y * width, width, first: 2, step: 4);
            }
            else
            {
                // Three numbers of ten bits in each four bytes.
                var pixels = MemoryMarshal.Cast<byte, uint>(from);
                Span<ushort> luma = Numbers(picture.Luma)[(y * width)..], cb = Numbers(picture.Cb)[(y * width)..], cr = Numbers(picture.Cr)[(y * width)..];
                for (var x = 0; x < width; x++) (cb[x], luma[x], cr[x]) = ((ushort)(pixels[x] & 1023), (ushort)(pixels[x] >> 10 & 1023), (ushort)(pixels[x] >> 20 & 1023));
            }
        }
        return picture;
    }

    /// <summary>A picture as Android keeps one: each plane by itself, whose rows and numbers may lie apart by more than they take.</summary>
    /// <param name="width">The picture's width.</param>
    /// <param name="height">Its height.</param>
    /// <param name="kind">What its numbers are.</param>
    /// <param name="luma">How bright each pixel is.</param>
    /// <param name="cb">How blue each colour is.</param>
    /// <param name="cr">How red.</param>
    /// <param name="left">How many pixels in the picture starts, as a codec works in whole blocks. Even where two pixels share a colour.</param>
    /// <param name="top">How many rows down.</param>
    /// <exception cref="FailedDecoderException">There are fewer than the picture has.</exception>
    public static HevcPicture FromParts(int width, int height, HevcSamples kind, HevcPlane luma, HevcPlane cb, HevcPlane cr, int left = 0, int top = 0)
    {
        luma = luma.From(left, top);
        cb = cb.From(kind.Across(left), kind.Down(top));
        cr = cr.From(kind.Across(left), kind.Down(top));
        int across = kind.Across(width), down = kind.Down(height);
        if (width <= 0 || height <= 0 || !Holds(luma, width, height) || !Holds(cb, across, down) || !Holds(cr, across, down)) throw TooFew();
        var picture = Empty(width, height, kind);
        TakeAll(luma, picture.Luma, width, height);
        TakeAll(cb, picture.Cb, across, down);
        TakeAll(cr, picture.Cr, across, down);
        return picture;

        // The last row may end with its last number, with nothing after it.
        bool Holds(HevcPlane plane, int count, int rows)
        {
            var taken = (long)(count - 1) * plane.Step + kind.Bytes;
            return plane.Step >= kind.Bytes && plane.Step % kind.Bytes == 0 && plane.Row >= taken && (rows - 1L) * plane.Row + taken <= plane.Bytes.Length;
        }

        void TakeAll(HevcPlane plane, byte[] to, int count, int rows)
        {
            var taken = (count - 1) * plane.Step + kind.Bytes;
            // A row at a time out of the codec's own memory, which may be slow to read number by number.
            var row = new byte[taken];
            for (var y = 0; y < rows; y++)
            {
                plane.Bytes.Slice(y * plane.Row, taken).CopyTo(row);
                picture.Take(row, to, y * count, count, first: 0, plane.Step / kind.Bytes);
            }
        }
    }

    private static FailedDecoderException TooFew() => new("The system's HEVC decoder handed back less than a picture.");

    private static HevcPicture Empty(int width, int height, HevcSamples kind)
    {
        var colours = kind.Across(width) * kind.Down(height) * kind.Bytes;
        return new HevcPicture(width, height, new byte[width * height * kind.Bytes], new byte[colours], new byte[colours], kind);
    }

    private static Span<ushort> Numbers(byte[] plane) => MemoryMarshal.Cast<byte, ushort>(plane.AsSpan());

    // Takes so many numbers of a row, every so many of them, into one of the picture's own.
    private void Take(ReadOnlySpan<byte> row, byte[] plane, int at, int count, int first, int step)
    {
        if (Samples.Bytes == 1)
        {
            if (step == 1) row[..count].CopyTo(plane.AsSpan(at));
            else for (var i = 0; i < count; i++) plane[at + i] = row[first + i * step];
            return;
        }
        var from = MemoryMarshal.Cast<byte, ushort>(row);
        var to = Numbers(plane)[at..];
        for (var i = 0; i < count; i++) to[i] = (ushort)(from[first + i * step] >> Below);
    }
}

/// <summary>
/// The system's own HEVC decoder, which is all of a HEIC Trovolve leaves to the system (docs/adr/0003): Media Foundation's
/// on Windows, a phone's codec on Android. Trovolve has none of its own, and ships none.
/// </summary>
public interface IHevcDecoder
{
    /// <summary>What the person has to add before the system can decode any HEVC; null while it can, as on every system but Windows.</summary>
    SystemPart? Missing => null;

    /// <summary>Whether it decodes pictures of this kind and size at all; a photo of one it does not is never offered to it.</summary>
    /// <param name="samples">What the numbers of the pictures are.</param>
    /// <param name="width">How wide each picture is, a tile where the photo is in tiles.</param>
    /// <param name="height">How high.</param>
    bool Takes(HevcSamples samples, int width, int height) => true;

    /// <summary>Decodes the pictures one file holds, one after another; it may take in several before it hands the first back.</summary>
    /// <param name="images">The coded pictures, all of one size and kind, whose numbers are handed back as they were coded: none made into another kind.</param>
    /// <param name="ct">Stops it between two pictures.</param>
    /// <returns>Each picture, in the same order.</returns>
    /// <exception cref="UnreadableImageException">One could not be decoded, or the system lacks the decoder, which the message says how to get.</exception>
    /// <exception cref="FailedDecoderException">The decoder failed or stalled, and may not another time.</exception>
    IEnumerable<HevcPicture> Decode(IEnumerable<HevcImage> images, CancellationToken ct);
}
