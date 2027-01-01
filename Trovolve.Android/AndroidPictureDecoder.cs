using System.Runtime.InteropServices;
using Android.Graphics;
using Trovolve.Domain.Imaging;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;
using Trovolve.Infrastructure.Imaging;

namespace Trovolve.AndroidApp;

/// <summary>
/// Decodes pictures with Android's own decoder, which is all but the HEIC Trovolve reads itself (<see cref="AndroidPictures"/>):
/// whole, the right way up, in the colours the decoder finds in them. Trovolve then turns those to standard ones, or Android
/// does where Trovolve does not know them. Asked for standard colours outright, as it once was, Android 17 leaves an iPhone's
/// as they are, and Android 16 fails on its HDR photos (docs/adr/0003).
/// </summary>
public sealed class AndroidPictureDecoder : IPictureDecoder
{
    // Android's own, one of each for the whole app, which every picture being decoded shares: never let go of.
    private static readonly ColorSpace DisplayP3 = ColorSpace.Get(ColorSpace.Named.DisplayP3!)!;
    private static readonly ColorSpace Standard = ColorSpace.Get(ColorSpace.Named.Srgb!)!;

    // How many rows are copied at a time, by each core; and turned to standard colours by Android, as a second whole picture
    // would take half as much memory again.
    private const int Rows = 64;

    /// <summary>The phone's HEVC codecs, from which photos in ten bits can be kept.</summary>
    /// <param name="clock">The clock a codec that stalls is told by.</param>
    public static TenBitRoute Codecs(TimeProvider clock) => new(new CodecHevcDecoder(new MediaCodecs(), clock), clock);

    /// <summary>How the app reads every picture: this decoder, and Trovolve's own HEIC reader around the phone's HEVC codecs.</summary>
    /// <param name="codecs">The phone's codecs.</param>
    public static AndroidPictures WithTrovolvesHeic(IHevcDecoder codecs) => new(codecs, new AndroidPictureDecoder());

    /// <inheritdoc />
    /// <remarks>Never kept with a picture: <see cref="AndroidPictures"/> has the names a record is given.</remarks>
    public IReadOnlyList<string> Names { get; } = ["Android's own"];

    /// <inheritdoc />
    public (int Width, int Height)? SizeOf(byte[] picture, PictureFormat format)
    {
        using var asked = new BitmapFactory.Options { InJustDecodeBounds = true };
        BitmapFactory.DecodeByteArray(picture, 0, picture.Length, asked);
        return asked.OutWidth > 0 && asked.OutHeight > 0 ? (asked.OutWidth, asked.OutHeight) : null;
    }

    /// <inheritdoc />
    public Task<DecodedPicture> DecodeAsync(byte[] picture, PictureFormat format, CancellationToken ct) => Task.Run(() => Decode(picture, format, ct), ct);

    private DecodedPicture Decode(byte[] picture, PictureFormat format, CancellationToken ct)
    {
        // A JPEG's profile is taken out, so that its pixels come as they are, and Trovolve converts from it, as on Windows: Android
        // takes several times as long to, and Android 11 makes them a little darker.
        ColourConversion? own = null;
        if (format == PictureFormat.Jpeg) picture = JpegProfile.TakenOut(picture, out own) ?? picture;
        var at = System.Diagnostics.Stopwatch.GetTimestamp();
        using var asked = new AsItIs { Half = Trial.Half && format == PictureFormat.Jpeg };
        Bitmap? image = null;
        try
        {
            // Java's own copy of the file, let go of as soon as the picture is out of it.
            using (var file = Java.Nio.ByteBuffer.Wrap(picture)!)
            using (var source = ImageDecoder.CreateSource(file))
                image = ImageDecoder.DecodeBitmap(source, asked);
            if (asked.TooLarge is var (across, down)) throw new UnreadableImageException($"The picture is {across:N0} × {down:N0} pixels, more than Trovolve reads here.");
            at = Trial.Add(2, at);
            var colours = image.ColorSpace;
            var isDisplayP3 = colours?.Equals(DisplayP3) == true;
            // Pixels Trovolve can take as they are: four bytes each, none see-through, in colours it knows.
            var asTheyAre = !image.HasAlpha && Bitmap.Config.Argb8888!.Equals(image.GetConfig()) && (isDisplayP3 || colours?.IsSrgb == true);
            if (Trial.Once && asTheyAre && format == PictureFormat.Jpeg && Math.Max(image.Width, image.Height) > 512)
            {
                var (toWidth, toHeight) = DecodedPicture.Fit(image.Width, image.Height, 512);
                var small = Once(image, isDisplayP3, own, toWidth, toHeight, ct);
                Trial.Add(3, at);
                return new DecodedPicture(toWidth, toHeight, small) { Whole = (image.Width, image.Height) };
            }
            var rgb = asTheyAre ? AsTheyAre(image, ct) : InStandardColours(image, ct);
            if (asTheyAre && isDisplayP3) ColourConversion.DisplayP3.TryConvert(rgb, ct);
            own?.TryConvert(rgb, ct);
            if (format == PictureFormat.Heic) ColourConversion.LeftBySystem(picture, asked.TakenForStandard)?.TryConvert(rgb, ct);
            Trial.Add(3, at);
            return new DecodedPicture(image.Width, image.Height, rgb);
        }
        // Android's own word for a picture it cannot decode, for any reason; the rest of Trovolve knows it by one of its own.
        catch (Java.IO.IOException e) { throw new UnreadableImageException(e.Message ?? "The picture could not be decoded.", e); }
        catch (Java.Lang.OutOfMemoryError e) { throw new UnreadableImageException("This phone has too little memory free to decode the picture.", e); }
        finally
        {
            // Its pixels are let go of now, not when Java next clears up.
            image?.Recycle();
            image?.Dispose();
        }
    }

    private static unsafe byte[] Once(Bitmap image, bool isDisplayP3, ColourConversion? own, int across, int down, CancellationToken ct)
    {
        int width = image.Width, height = image.Height, stride = image.RowBytes;
        var from = image.LockPixels();
        var convert = (isDisplayP3 ? ColourConversion.DisplayP3 : own)?.Prepared();
        try
        {
            return Pixels.Resize((first, rgb) =>
            {
                for (var y = 0; y * width * 3 < rgb.Length; y++) Pixels.WithoutAlpha(new ReadOnlySpan<byte>((byte*)from + (long)(first + y) * stride, width * 4), rgb.Slice(y * width * 3, width * 3));
                convert?.Invoke(rgb, rgb);
            }, width, height, across, down, ct);
        }
        finally { image.UnlockPixels(); }
    }

    // The picture's pixels in the colours it came in, shared out over the processor's cores.
    private static byte[] AsTheyAre(Bitmap image, CancellationToken ct)
    {
        int width = image.Width, height = image.Height, stride = image.RowBytes;
        // Every byte of it is written, so none is cleared first.
        var rgb = GC.AllocateUninitializedArray<byte>(width * height * 3);
        var from = image.LockPixels();
        try
        {
            Parallel.For(0, (height + Rows - 1) / Rows, new ParallelOptions { MaxDegreeOfParallelism = System.Environment.ProcessorCount, CancellationToken = ct }, part =>
            {
                int top = part * Rows, rows = Math.Min(Rows, height - top);
                CopyRows(from + top * stride, stride, width, rows, rgb.AsSpan(top * width * 3));
            });
        }
        finally { image.UnlockPixels(); }
        return rgb;
    }

    // The picture's pixels in standard colours, three bytes each, row by row: Android converts them as it draws them.
    private static byte[] InStandardColours(Bitmap image, CancellationToken ct)
    {
        int width = image.Width, height = image.Height;
        var rgb = new byte[width * height * 3];
        using var part = Bitmap.CreateBitmap(width, Math.Min(Rows, height), Bitmap.Config.Argb8888!, image.HasAlpha, Standard)!;
        try
        {
            using var canvas = new Canvas(part);
            for (var top = 0; top < height; top += Rows)
            {
                ct.ThrowIfCancellationRequested();
                if (image.HasAlpha) part.EraseColor(0);
                canvas.DrawBitmap(image, 0, -top, null);
                Copy(part, Math.Min(Rows, height - top), rgb.AsSpan(top * width * 3));
            }
            return rgb;
        }
        finally { part.Recycle(); }
    }

    private static void Copy(Bitmap part, int rows, Span<byte> rgb)
    {
        var width = part.Width;
        if (part.HasAlpha)
        {
            // Android keeps colours the fainter the more see-through they are, and gives them back whole only this way.
            var pixels = new int[width * rows];
            part.GetPixels(pixels, 0, width, 0, 0, width, rows);
            for (int i = 0, to = 0; i < pixels.Length; i++, to += 3)
                (rgb[to], rgb[to + 1], rgb[to + 2]) = ((byte)(pixels[i] >> 16), (byte)(pixels[i] >> 8), (byte)pixels[i]);
            return;
        }
        var from = part.LockPixels();
        try { CopyRows(from, part.RowBytes, width, rows, rgb); }
        finally { part.UnlockPixels(); }
    }

    private static void CopyRows(IntPtr from, int stride, int width, int rows, Span<byte> rgb)
    {
        var row = new byte[width * 4];
        for (var y = 0; y < rows; y++)
        {
            Marshal.Copy(from + y * stride, row, 0, row.Length);
            Pixels.WithoutAlpha(row, rgb.Slice(y * width * 3, width * 3));
        }
    }

    /// <summary>Asks for a picture as it is, with its pixels in memory, and notes the colours Android takes it to be in.</summary>
    private sealed class AsItIs : Java.Lang.Object, ImageDecoder.IOnHeaderDecodedListener
    {
        /// <summary>Whether Android takes the picture's colours for standard ones.</summary>
        public bool TakenForStandard { get; private set; }

        /// <summary>Research: Android's own halving.</summary>
        public bool Half { get; init; }

        /// <summary>The picture's size when it is too large to be decoded whole; null when it is not.</summary>
        public (int Width, int Height)? TooLarge { get; private set; }

        /// <inheritdoc />
        public void OnHeaderDecoded(ImageDecoder decoder, ImageDecoder.ImageInfo info, ImageDecoder.Source source)
        {
            // Asked of the decoder itself, as a file whose size could not be told beforehand comes here without its room.
            if (Math.Max(info.Size.Width, info.Size.Height) > DecodedPicture.MaxEdge || (long)info.Size.Width * info.Size.Height > DecodingRoom.OnAPhone * 2)
            {
                TooLarge = (info.Size.Width, info.Size.Height);
                // It cannot be stopped from here, so as little as can be is decoded.
                decoder.SetTargetSize(1, 1);
            }
            TakenForStandard = info.ColorSpace?.IsSrgb == true;
            if (Half && Math.Min(info.Size.Width, info.Size.Height) > 1024) decoder.SetTargetSampleSize(2);
            decoder.Allocator = ImageDecoderAllocator.Software;
            // With something to do after decoding, Android 16 leaves out an HDR photo's gain map, which it fails on.
            decoder.PostProcessor = new Nothing();
        }
    }

    /// <summary>Something for Android to do to a picture once it is decoded, which changes nothing.</summary>
    private sealed class Nothing : Java.Lang.Object, IPostProcessor
    {
        /// <inheritdoc />
        public int OnPostProcess(Canvas canvas) => (int)Format.Unknown;
    }
}
