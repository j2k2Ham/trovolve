using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace Trovolve.Infrastructure.Imaging;

/// <summary>
/// Pictures resized here, the same way whatever system decoded them, so that the measures taken from them are alike on
/// every computer.
/// </summary>
public static class Pixels
{
    /// <summary>Keeps a run of pixels of four bytes (red, green, blue, and how see-through it is) as three bytes each.</summary>
    /// <param name="rgba">The pixels as a system draws them.</param>
    /// <param name="rgb">Where they go, three bytes for each.</param>
    public static void WithoutAlpha(ReadOnlySpan<byte> rgba, Span<byte> rgb)
    {
        int from = 0, to = 0;
        // Four pixels at a time: the four bytes left over at the end of each are written over by the next four.
        for (; to + 16 <= rgb.Length && from + 16 <= rgba.Length; from += 16, to += 12)
            Vector128.Shuffle(Vector128.Create(rgba[from..]), Vector128.Create((byte)0, 1, 2, 4, 5, 6, 8, 9, 10, 12, 13, 14, 255, 255, 255, 255)).CopyTo(rgb[to..]);
        for (; from < rgba.Length; from += 4, to += 3)
            (rgb[to], rgb[to + 1], rgb[to + 2]) = (rgba[from], rgba[from + 1], rgba[from + 2]);
    }

    // How many rows of a picture a core turns at a time: what they hold stays close at hand for the processor.
    private const int RowsTurnedAtOnce = 16;

    /// <summary>A whole picture turned the right way up, three bytes a pixel, row by row from the top: shared out over the processor's cores.</summary>
    /// <param name="width">How many pixels across it is stored.</param>
    /// <param name="height">How many down.</param>
    /// <param name="orientation">How it is to be turned, as EXIF numbers it: 1 as it is stored, and so any number but 2 to 8.</param>
    /// <param name="read">Copies stored rows, four bytes a pixel, to the start of an array: the first row, the array, and how many bytes. Called from several threads at once.</param>
    /// <param name="anything">Whether any pixel was drawn at all, by how see-through each is.</param>
    public static byte[] Upright(int width, int height, int orientation, Action<int, byte[], int> read, out bool anything)
    {
        var across = orientation is >= 5 and <= 8 ? height : width;
        // Where the first pixel stored goes, and how far on each next one of its row and of its column does.
        var (first, along, below) = orientation switch
        {
            2 => (width - 1, -1, across),
            3 => (width * height - 1, -1, -across),
            4 => ((height - 1) * across, 1, -across),
            5 => (0, across, 1),
            6 => (across - 1, across, -1),
            7 => (width * height - 1, -across, -1),
            8 => ((width - 1) * across, -across, 1),
            _ => (0, 1, across),
        };
        var rgb = new byte[width * height * 3];
        var drawn = false;
        Parallel.For(0, (height + RowsTurnedAtOnce - 1) / RowsTurnedAtOnce, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount },
            () => new byte[RowsTurnedAtOnce * width * 4],
            (share, _, rows) =>
            {
                int top = share * RowsTurnedAtOnce, count = Math.Min(RowsTurnedAtOnce, height - top);
                var rgba = rows.AsSpan(0, count * width * 4);
                read(top, rows, rgba.Length);
                if (!Volatile.Read(ref drawn) && IsDrawn(rgba)) Volatile.Write(ref drawn, true);
                if (along == 1 && below == across) WithoutAlpha(rgba, rgb.AsSpan(top * width * 3, count * width * 3));
                else Turn(rgba, width, count, rgb, first + top * below, along, below);
                return rows;
            }, _ => { });
        anything = drawn;
        return rgb;
    }

    // Down each column before the next, as a picture on its side then fills each of its own rows in turn.
    private static void Turn(ReadOnlySpan<byte> rgba, int width, int rows, Span<byte> rgb, int first, int along, int below)
    {
        for (var x = 0; x < width; x++)
            for (int y = 0, from = x * 4, to = (first + x * along) * 3; y < rows; y++, from += width * 4, to += below * 3)
                (rgb[to], rgb[to + 1], rgb[to + 2]) = (rgba[from], rgba[from + 1], rgba[from + 2]);
    }

    private static bool IsDrawn(ReadOnlySpan<byte> rgba)
    {
        for (var alpha = 3; alpha < rgba.Length; alpha += 4)
            if (rgba[alpha] != 0) return true;
        return false;
    }

    /// <summary>
    /// The picture at another size, each pixel the average of the area of the picture it covers: a picture reduced loses
    /// detail evenly, with no pixel skipped. Larger, each pixel takes the colour of the one it falls in.
    /// </summary>
    /// <param name="rgb">The pixels, three bytes each, row by row.</param>
    /// <param name="width">Its width.</param>
    /// <param name="height">Its height.</param>
    /// <param name="toWidth">The width wanted.</param>
    /// <param name="toHeight">The height wanted.</param>
    public static byte[] Resize(ReadOnlySpan<byte> rgb, int width, int height, int toWidth, int toHeight)
        => Resize(rgb, width, height, toWidth, toHeight, Vector128.IsHardwareAccelerated);

    /// <summary>
    /// The same, several numbers at a time or one by one. Both do the same sums in the same order, so they give the same
    /// bytes, whatever the processor: a picture measures alike on every computer.
    /// </summary>
    /// <param name="rgb">The pixels, three bytes each, row by row.</param>
    /// <param name="width">Its width.</param>
    /// <param name="height">Its height.</param>
    /// <param name="toWidth">The width wanted.</param>
    /// <param name="toHeight">The height wanted.</param>
    /// <param name="fast">Whether to work on several numbers at a time (SIMD), which is slower than one by one on a processor that cannot.</param>
    public static byte[] Resize(ReadOnlySpan<byte> rgb, int width, int height, int toWidth, int toHeight, bool fast)
    {
        if (width == toWidth && height == toHeight) return rgb.ToArray();
        var resized = new byte[toHeight * toWidth * 3];
        ResizeRows(rgb, null, width, height, Spans(width, toWidth), Spans(height, toHeight), 0, resized, fast);
        return resized;
    }

    /// <summary>The same for a whole picture, shared out over the processor's cores: the same bytes, sooner.</summary>
    /// <param name="rgb">The pixels, three bytes each, row by row.</param>
    /// <param name="width">Its width.</param>
    /// <param name="height">Its height.</param>
    /// <param name="toWidth">The width wanted.</param>
    /// <param name="toHeight">The height wanted.</param>
    /// <param name="ct">Stops it part way.</param>
    public static byte[] Resize(byte[] rgb, int width, int height, int toWidth, int toHeight, CancellationToken ct)
        => Resize(rgb, null, width, height, toWidth, toHeight, ct);

    /// <summary>Gives some of a picture's rows, three bytes a pixel. Called from several threads at once.</summary>
    /// <param name="first">The first row wanted.</param>
    /// <param name="rgb">Where they go: as many rows as there is room for.</param>
    public delegate void ReadRows(int first, Span<byte> rgb);

    /// <summary>
    /// The same for a picture read a few rows at a time, as they are needed, so that it is never held whole a second time
    /// where a system keeps it in a form of its own: the same bytes again.
    /// </summary>
    /// <param name="read">Gives the picture's rows. A row may be asked for more than once.</param>
    /// <param name="width">Its width.</param>
    /// <param name="height">Its height.</param>
    /// <param name="toWidth">The width wanted.</param>
    /// <param name="toHeight">The height wanted.</param>
    /// <param name="ct">Stops it part way.</param>
    public static byte[] Resize(ReadRows read, int width, int height, int toWidth, int toHeight, CancellationToken ct)
        => Resize([], read, width, height, toWidth, toHeight, ct);

    private static byte[] Resize(byte[] rgb, ReadRows? read, int width, int height, int toWidth, int toHeight, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var across = Spans(width, toWidth);
        var down = Spans(height, toHeight);
        var resized = new byte[toHeight * toWidth * 3];
        Parallel.For(0, (toHeight + RowsAShare - 1) / RowsAShare, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount, CancellationToken = ct }, share =>
        {
            int first = share * RowsAShare, rows = Math.Min(RowsAShare, toHeight - first);
            ResizeRows(rgb, read, width, height, across, down, first, resized.AsSpan(first * toWidth * 3, rows * toWidth * 3), Vector128.IsHardwareAccelerated);
        });
        return resized;
    }

    // How many rows of the new size a core makes at a time.
    private const int RowsAShare = 32;

    // As many rows of the new size as there is room for, from the one named on.
    private static void ResizeRows(ReadOnlySpan<byte> rgb, ReadRows? read, int width, int height, (int First, float[] Weights)[] across, (int First, float[] Weights)[] down,
        int firstRow, Span<byte> resized, bool fast)
    {
        // The rows are narrowed a few at a time as they are needed, and each added to the rows of the new size it falls in.
        // Those last narrowed are kept, as a row can fall in two of the new size, or in many when the picture grows.
        // Every row has room for one number more, as the fast way takes a pixel with the number after it.
        int rowLength = width * 3, newLength = across.Length * 3;
        var narrowed = new float[RowsAtOnce * (newLength + 1)];
        var floats = new float[fast ? RowsAtOnce * (rowLength + 1) : 0];
        var sums = new float[newLength];
        var taken = new byte[read is null ? 0 : RowsAtOnce * rowLength];
        int held = 0, rows = 0;
        for (var y = 0; y < resized.Length / newLength; y++)
        {
            Array.Clear(sums);
            var (first, weights) = down[firstRow + y];
            for (var k = 0; k < weights.Length; k++)
            {
                if (first + k >= held + rows)
                {
                    held = first + k;
                    rows = Math.Min(RowsAtOnce, height - held);
                    var next = read is null ? rgb.Slice(held * rowLength, rows * rowLength) : taken.AsSpan(0, rows * rowLength);
                    read?.Invoke(held, taken.AsSpan(0, rows * rowLength));
                    if (fast) NarrowFast(next, rows, floats, across, narrowed);
                    else Narrow(next, rows, across, narrowed);
                }
                var row = narrowed.AsSpan((first + k - held) * (newLength + 1), newLength);
                if (fast) AddFast(row, weights[k], sums);
                else Add(row, weights[k], sums);
            }
            for (var x = 0; x < newLength; x++) resized[y * newLength + x] = (byte)Math.Clamp(MathF.Round(sums[x]), 0, 255);
        }
    }

    // How many rows are narrowed at once: NarrowFourRows works on them side by side, and never waits for one sum to begin the next.
    private const int RowsAtOnce = 4;

    private static void Narrow(ReadOnlySpan<byte> rgb, int rows, (int First, float[] Weights)[] across, Span<float> narrowed)
    {
        int rowLength = rgb.Length / rows, newLength = across.Length * 3;
        for (var row = 0; row < rows; row++)
            for (var x = 0; x < across.Length; x++)
            {
                var (first, weights) = across[x];
                float r = 0, g = 0, b = 0;
                for (var k = 0; k < weights.Length; k++)
                {
                    var at = row * rowLength + (first + k) * 3;
                    r += rgb[at] * weights[k];
                    g += rgb[at + 1] * weights[k];
                    b += rgb[at + 2] * weights[k];
                }
                var to = row * (newLength + 1) + x * 3;
                (narrowed[to], narrowed[to + 1], narrowed[to + 2]) = (r, g, b);
            }
    }

    private static void Add(ReadOnlySpan<float> row, float weight, Span<float> sums)
    {
        for (var x = 0; x < sums.Length; x++) sums[x] += row[x] * weight;
    }

    // The same as Narrow, a whole pixel at a time, and four rows at once where there are four. Here and in all it calls, a
    // number is multiplied by its weight and then added to its sum. Done as one step, as many processors can, that would be
    // rounded once in place of twice, and come out unlike the plain way's.
    private static void NarrowFast(ReadOnlySpan<byte> rgb, int rows, Span<float> floats, (int First, float[] Weights)[] across, Span<float> narrowed)
    {
        int rowLength = rgb.Length / rows, newLength = across.Length * 3;
        for (var row = 0; row < rows; row++) ToFloats(rgb.Slice(row * rowLength, rowLength), floats.Slice(row * (rowLength + 1), rowLength));
        if (rows == RowsAtOnce) NarrowFourRows(floats, rowLength + 1, across, narrowed, newLength + 1);
        else
            for (var row = 0; row < rows; row++)
                NarrowOneRow(floats.Slice(row * (rowLength + 1), rowLength + 1), across, narrowed.Slice(row * (newLength + 1), newLength + 1));
    }

    private static void NarrowOneRow(ReadOnlySpan<float> row, (int First, float[] Weights)[] across, Span<float> narrowed)
    {
        for (var x = 0; x < across.Length; x++)
        {
            var (first, weights) = across[x];
            var sum = Vector128<float>.Zero;
            for (var k = 0; k < weights.Length; k++) sum += Vector128.Create(row[((first + k) * 3)..]) * weights[k];
            // The fourth number is written over by the next pixel, or is the one there is room for.
            sum.CopyTo(narrowed[(x * 3)..]);
        }
    }

    // This and the two below read and write without a check at every number, which would take longer than the sums. The
    // lengths are checked once instead: a row holds a number more than its pixels do, and no span reaches past its end (Spans).
    private static void NarrowFourRows(ReadOnlySpan<float> rows, int stride, (int First, float[] Weights)[] across, Span<float> narrowed, int newStride)
    {
        ref var from = ref MemoryMarshal.GetReference(rows[..(RowsAtOnce * stride)]);
        ref var to = ref MemoryMarshal.GetReference(narrowed[..(RowsAtOnce * newStride)]);
        for (var x = 0; x < across.Length; x++)
        {
            var (first, weights) = across[x];
            Vector128<float> sum0 = default, sum1 = default, sum2 = default, sum3 = default;
            for (var k = 0; k < weights.Length; k++)
            {
                var weight = Vector128.Create(weights[k]);
                var at = (first + k) * 3;
                sum0 += Vector128.LoadUnsafe(ref from, (nuint)at) * weight;
                sum1 += Vector128.LoadUnsafe(ref from, (nuint)(at + stride)) * weight;
                sum2 += Vector128.LoadUnsafe(ref from, (nuint)(at + 2 * stride)) * weight;
                sum3 += Vector128.LoadUnsafe(ref from, (nuint)(at + 3 * stride)) * weight;
            }
            sum0.StoreUnsafe(ref to, (nuint)(x * 3));
            sum1.StoreUnsafe(ref to, (nuint)(x * 3 + newStride));
            sum2.StoreUnsafe(ref to, (nuint)(x * 3 + 2 * newStride));
            sum3.StoreUnsafe(ref to, (nuint)(x * 3 + 3 * newStride));
        }
    }

    private static void ToFloats(ReadOnlySpan<byte> bytes, Span<float> floats)
    {
        ref var from = ref MemoryMarshal.GetReference(bytes);
        ref var to = ref MemoryMarshal.GetReference(floats[..bytes.Length]);
        var i = 0;
        for (; i <= bytes.Length - Vector128<byte>.Count; i += Vector128<byte>.Count)
        {
            var (low, high) = Vector128.Widen(Vector128.LoadUnsafe(ref from, (nuint)i));
            var (a, b) = Vector128.Widen(low);
            var (c, d) = Vector128.Widen(high);
            Vector128.ConvertToSingle(a.AsInt32()).StoreUnsafe(ref to, (nuint)i);
            Vector128.ConvertToSingle(b.AsInt32()).StoreUnsafe(ref to, (nuint)i + 4);
            Vector128.ConvertToSingle(c.AsInt32()).StoreUnsafe(ref to, (nuint)i + 8);
            Vector128.ConvertToSingle(d.AsInt32()).StoreUnsafe(ref to, (nuint)i + 12);
        }
        for (; i < bytes.Length; i++) floats[i] = bytes[i];
    }

    private static void AddFast(ReadOnlySpan<float> row, float weight, Span<float> sums)
    {
        ref var from = ref MemoryMarshal.GetReference(row[..sums.Length]);
        ref var to = ref MemoryMarshal.GetReference(sums);
        var x = 0;
        for (; x <= sums.Length - Vector128<float>.Count; x += Vector128<float>.Count)
            (Vector128.LoadUnsafe(ref to, (nuint)x) + Vector128.LoadUnsafe(ref from, (nuint)x) * weight).StoreUnsafe(ref to, (nuint)x);
        for (; x < sums.Length; x++) sums[x] += row[x] * weight;
    }

    // For each pixel of the new size, the first pixel of the old it covers and how much of each it takes, adding up to one.
    private static (int First, float[] Weights)[] Spans(int from, int to)
    {
        var scale = (double)from / to;
        var spans = new (int, float[])[to];
        for (var i = 0; i < to; i++)
        {
            double start = i * scale, end = (i + 1) * scale;
            var first = (int)Math.Floor(start);
            var last = Math.Min(from - 1, (int)Math.Ceiling(end) - 1);
            var weights = new float[last - first + 1];
            for (var k = first; k <= last; k++) weights[k - first] = (float)((Math.Min(end, k + 1) - Math.Max(start, k)) / (end - start));
            spans[i] = (first, weights);
        }
        return spans;
    }
}
