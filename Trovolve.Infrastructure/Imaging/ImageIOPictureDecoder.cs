using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Infrastructure.Imaging;

/// <summary>
/// Decodes pictures with ImageIO, Apple's own decoder, which reads HEIC, JPEG and the rest on every Mac, iPhone and iPad:
/// whole, in standard colours, then turned the right way up. Reached through its C functions, so that one class
/// serves them all and the computer's program needs no Apple framework of .NET's.
/// </summary>
[SupportedOSPlatform("macos"), SupportedOSPlatform("ios")]
[ExcludeFromCodeCoverage(Justification = "Calls Apple's ImageIO, which only a Mac, an iPhone or an iPad has: the picture decoders' tests run it on GitHub's Mac machines, and the iPhone app's check in the simulator.")]
public sealed class ImageIOPictureDecoder : IPictureDecoder
{
    private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const string ImageIO = "/System/Library/Frameworks/ImageIO.framework/ImageIO";
    private const string LibSystem = "/usr/lib/libSystem.dylib";
    private const string CoreGraphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
    private const int IntNumber = 9, Utf8 = 0x08000100, HighQuality = 3;

    // Where a picture keeps how see-through each pixel is, as CoreGraphics numbers it.
    private const int AlphaNone = 0, PremultipliedLast = 1, NoneSkipLast = 5, NoneSkipFirst = 6;

    private static readonly Lazy<Keys> Constants = new(() => new Keys());

    /// <inheritdoc />
    public IReadOnlyList<string> Names { get; } = [AppleChip.ImageIO];

    /// <inheritdoc />
    public Task<DecodedPicture> DecodeAsync(byte[] picture, PictureFormat format, CancellationToken ct)
        => Task.Run(() => Decode(picture, format), ct);

    /// <inheritdoc />
    public (int Width, int Height)? SizeOf(byte[] picture, PictureFormat format)
    {
        using var opened = new Opened(picture, format);
        return opened.Width > 0 && opened.Height > 0 ? opened.Upright : null;
    }

    private static DecodedPicture Decode(byte[] picture, PictureFormat format)
    {
        using var opened = new Opened(picture, format);
        if (!opened.IsPicture) throw new UnreadableImageException("The picture could not be read.");
        if (opened.Width <= 0 || opened.Height <= 0) throw new UnreadableImageException("The picture does not say how large it is.");
        if (opened.Width > DecodedPicture.MaxEdge || opened.Height > DecodedPicture.MaxEdge || (long)opened.Width * opened.Height * 3 > Array.MaxLength)
            throw new UnreadableImageException($"The picture says it is {opened.Width:N0} × {opened.Height:N0} pixels, larger than any Trovolve reads.");
        // As it is stored, at four bytes a pixel, in memory that is the system's: given back at once, where the collector
        // would keep it a while, and cleared by the system only as it is written to, by when ImageIO has let go of its own.
        var drawn = calloc((nint)opened.Width * opened.Height, 4);
        if (drawn == IntPtr.Zero) throw new UnreadableImageException("There is not enough memory to decode the picture.");
        try
        {
            var opaque = Draw(opened, drawn, Constants.Value);
            var rgb = Upright(drawn, opened, out var anything);
            // ImageIO says nothing of a picture it could not decode: it draws none of it. Taken as black, two damaged photos
            // would be copies of each other.
            if (opaque && !anything) throw new UnreadableImageException("The picture could not be decoded.");
            return new DecodedPicture(opened.Upright.Across, opened.Upright.Down, rgb);
        }
        finally
        {
            free(drawn);
        }
    }

    // Draws the picture in standard colours, just as it is stored, and says whether it is one that can hide nothing. Drawn
    // whole and only once, as ImageIO decodes it as it is drawn, and again for each drawing. (A thumbnail as large as the
    // picture holds the same pixels, but ImageIO makes one from a second copy, eight times as slowly for a HEIC in a
    // simulator.)
    private static bool Draw(Opened opened, IntPtr to, Keys keys)
    {
        var image = opened.Whole();
        if (image == IntPtr.Zero) throw new UnreadableImageException("The picture could not be decoded.");
        var colours = CGColorSpaceCreateWithName(keys.Srgb);
        try
        {
            var context = CGBitmapContextCreate(to, opened.Width, opened.Height, 8, opened.Width * 4, colours, PremultipliedLast);
            if (context == IntPtr.Zero) throw new UnreadableImageException("The picture could not be drawn.");
            CGContextSetInterpolationQuality(context, HighQuality);
            CGContextDrawImage(context, new Rect(0, 0, opened.Width, opened.Height), image);
            CGContextRelease(context);
            return CGImageGetAlphaInfo(image) is AlphaNone or NoneSkipLast or NoneSkipFirst;
        }
        finally
        {
            CGColorSpaceRelease(colours);
            CGImageRelease(image);
        }
    }

    // The drawn picture turned the right way up, three bytes a pixel, row by row from the top; and whether anything was drawn.
    private static byte[] Upright(IntPtr drawn, Opened opened, out bool anything)
    {
        int width = opened.Width, height = opened.Height, across = opened.Upright.Across;
        // Where the first pixel stored goes, and how far on each next one of its row and of its column does (EXIF's numbers).
        var (first, along, below) = opened.Orientation switch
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
        var row = new byte[width * 4];
        var seen = 0;
        for (var y = 0; y < height; y++)
        {
            Marshal.Copy(drawn + (nint)y * row.Length, row, 0, row.Length);
            for (int from = 0, to = (first + y * below) * 3; from < row.Length; from += 4, to += along * 3)
            {
                (rgb[to], rgb[to + 1], rgb[to + 2]) = (row[from], row[from + 1], row[from + 2]);
                seen |= row[from + 3];
            }
        }
        anything = seen != 0;
        return rgb;
    }

    /// <summary>A picture's bytes as ImageIO takes them in: what they say of the picture, and the picture once asked for. Lets go of every object made, whatever happens.</summary>
    private sealed class Opened : IDisposable
    {
        private readonly List<IntPtr> _made = [];
        private readonly byte[] _picture;
        private readonly IntPtr _source;
        private readonly Keys _keys = Constants.Value;

        /// <summary>Takes a picture in, told what it is by its first bytes.</summary>
        public Opened(byte[] picture, PictureFormat format)
        {
            _picture = picture;
            var data = Keep(CFDataCreate(IntPtr.Zero, picture, picture.Length));
            var hint = Keep(CFStringCreateWithCString(IntPtr.Zero, TypeOf(format), Utf8));
            _source = Keep(CGImageSourceCreateWithData(data, Keep(Dictionary(_keys, (_keys.TypeHint, hint)))));
            IsPicture = _source != IntPtr.Zero && CGImageSourceGetCount(_source) >= 1;
            if (!IsPicture) return;
            var properties = Keep(CGImageSourceCopyPropertiesAtIndex(_source, 0, IntPtr.Zero));
            (Width, Height) = (Number(properties, _keys.PixelWidth), Number(properties, _keys.PixelHeight));
            // One that is no orientation at all turns nothing.
            Orientation = Number(properties, _keys.Orientation) is >= 1 and <= 8 and var turned ? turned : 1;
            Upright = Orientation >= 5 ? (Height, Width) : (Width, Height);
        }

        /// <summary>Whether ImageIO finds a picture in the bytes.</summary>
        public bool IsPicture { get; }

        /// <summary>The width it is stored at; 0 when it does not say.</summary>
        public int Width { get; }

        /// <summary>The height it is stored at; 0 when it does not say.</summary>
        public int Height { get; }

        /// <summary>How it is to be turned, as EXIF numbers it (1 to 8); 1, not at all, when it does not say.</summary>
        public int Orientation { get; }

        /// <summary>Its width and height the right way up.</summary>
        public (int Across, int Down) Upright { get; }

        /// <summary>
        /// The whole picture as it is stored, for the caller to let go of; nothing when there is none. Decoded only as it is
        /// drawn, and not kept after. A reduction of ImageIO's own would give it pixels of its own (PictureAnalyzer reduces
        /// every picture one way).
        /// </summary>
        public IntPtr Whole()
        {
            var image = CGImageSourceCreateImageAtIndex(_source, 0, Keep(Dictionary(_keys, (_keys.ShouldCache, _keys.False))));
            // Said to be in standard colours by iOS, though the file has a profile of its own: its numbers are as they were
            // stored, so given that profile it is drawn in its true colours. One the system cannot use is left as it is.
            var said = image == IntPtr.Zero ? IntPtr.Zero : CGColorSpaceGetName(CGImageGetColorSpace(image));
            if (said == IntPtr.Zero || !CFEqual(said, _keys.Srgb) || JpegProfile.Of(_picture) is not { } profile) return image;
            var colours = Keep(CGColorSpaceCreateWithICCData(Keep(CFDataCreate(IntPtr.Zero, profile, profile.Length))));
            var coloured = colours == IntPtr.Zero ? IntPtr.Zero : CGImageCreateCopyWithColorSpace(image, colours);
            if (coloured == IntPtr.Zero) return image;
            CGImageRelease(image);
            return coloured;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            for (var i = _made.Count - 1; i >= 0; i--) CFRelease(_made[i]);
        }

        private IntPtr Keep(IntPtr thing)
        {
            if (thing != IntPtr.Zero) _made.Add(thing);
            return thing;
        }
    }

    private static string TypeOf(PictureFormat format) => format switch
    {
        PictureFormat.Jpeg => "public.jpeg",
        PictureFormat.Png => "public.png",
        PictureFormat.Gif => "com.compuserve.gif",
        PictureFormat.Bmp => "com.microsoft.bmp",
        PictureFormat.Tiff => "public.tiff",
        PictureFormat.WebP => "org.webmproject.webp",
        PictureFormat.Avif => "public.avif",
        _ => "public.heic",
    };

    private static IntPtr Dictionary(Keys keys, params (IntPtr Key, IntPtr Value)[] pairs)
        => CFDictionaryCreate(IntPtr.Zero, [.. pairs.Select(p => p.Key)], [.. pairs.Select(p => p.Value)], pairs.Length, keys.KeyCallbacks, keys.ValueCallbacks);

    // A number among a picture's properties; 0 when it has none of that name.
    private static int Number(IntPtr properties, IntPtr key)
    {
        var number = properties == IntPtr.Zero ? IntPtr.Zero : CFDictionaryGetValue(properties, key);
        return number != IntPtr.Zero && CFNumberGetValue(number, IntNumber, out var value) ? value : 0;
    }

    /// <summary>The names ImageIO, CoreGraphics and CoreFoundation export, read from the frameworks once.</summary>
    private sealed class Keys
    {
        public readonly IntPtr ShouldCache, TypeHint, PixelWidth, PixelHeight, Orientation, Srgb, False, KeyCallbacks, ValueCallbacks;

        public Keys()
        {
            var imageIO = NativeLibrary.Load(ImageIO);
            var coreGraphics = NativeLibrary.Load(CoreGraphics);
            var coreFoundation = NativeLibrary.Load(CoreFoundation);
            IntPtr Name(IntPtr library, string name) => Marshal.ReadIntPtr(NativeLibrary.GetExport(library, name));
            ShouldCache = Name(imageIO, "kCGImageSourceShouldCache");
            TypeHint = Name(imageIO, "kCGImageSourceTypeIdentifierHint");
            PixelWidth = Name(imageIO, "kCGImagePropertyPixelWidth");
            PixelHeight = Name(imageIO, "kCGImagePropertyPixelHeight");
            Orientation = Name(imageIO, "kCGImagePropertyOrientation");
            Srgb = Name(coreGraphics, "kCGColorSpaceSRGB");
            False = Name(coreFoundation, "kCFBooleanFalse");
            // The callbacks are structures, handed over where they are.
            KeyCallbacks = NativeLibrary.GetExport(coreFoundation, "kCFTypeDictionaryKeyCallBacks");
            ValueCallbacks = NativeLibrary.GetExport(coreFoundation, "kCFTypeDictionaryValueCallBacks");
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Rect(double X, double Y, double Width, double Height);

    [DllImport(CoreFoundation)] private static extern IntPtr CFDataCreate(IntPtr allocator, byte[] bytes, nint length);
    [DllImport(CoreFoundation)] private static extern IntPtr CFStringCreateWithCString(IntPtr allocator, [MarshalAs(UnmanagedType.LPUTF8Str)] string text, int encoding);
    [DllImport(CoreFoundation)] private static extern IntPtr CFDictionaryCreate(IntPtr allocator, IntPtr[] keys, IntPtr[] values, nint count, IntPtr keyCallbacks, IntPtr valueCallbacks);
    [DllImport(CoreFoundation)] private static extern IntPtr CFDictionaryGetValue(IntPtr dictionary, IntPtr key);
    [DllImport(CoreFoundation)] [return: MarshalAs(UnmanagedType.U1)] private static extern bool CFNumberGetValue(IntPtr number, nint type, out int value);
    [DllImport(CoreFoundation)] private static extern void CFRelease(IntPtr thing);
    [DllImport(CoreFoundation)] [return: MarshalAs(UnmanagedType.U1)] private static extern bool CFEqual(IntPtr one, IntPtr other);
    [DllImport(ImageIO)] private static extern IntPtr CGImageSourceCreateWithData(IntPtr data, IntPtr options);
    [DllImport(ImageIO)] private static extern nint CGImageSourceGetCount(IntPtr source);
    [DllImport(ImageIO)] private static extern IntPtr CGImageSourceCopyPropertiesAtIndex(IntPtr source, nint index, IntPtr options);
    [DllImport(ImageIO)] private static extern IntPtr CGImageSourceCreateImageAtIndex(IntPtr source, nint index, IntPtr options);
    [DllImport(CoreGraphics)] private static extern void CGImageRelease(IntPtr image);
    [DllImport(CoreGraphics)] private static extern int CGImageGetAlphaInfo(IntPtr image);
    [DllImport(CoreGraphics)] private static extern IntPtr CGImageGetColorSpace(IntPtr image);
    [DllImport(CoreGraphics)] private static extern IntPtr CGImageCreateCopyWithColorSpace(IntPtr image, IntPtr space);
    [DllImport(CoreGraphics)] private static extern IntPtr CGColorSpaceGetName(IntPtr space);
    [DllImport(CoreGraphics)] private static extern IntPtr CGColorSpaceCreateWithICCData(IntPtr data);
    [DllImport(CoreGraphics)] private static extern IntPtr CGColorSpaceCreateWithName(IntPtr name);
    [DllImport(CoreGraphics)] private static extern void CGColorSpaceRelease(IntPtr space);
    [DllImport(CoreGraphics)] private static extern IntPtr CGBitmapContextCreate(IntPtr data, nint width, nint height, nint bitsPerComponent, nint bytesPerRow, IntPtr space, uint bitmapInfo);
    [DllImport(CoreGraphics)] private static extern void CGContextSetInterpolationQuality(IntPtr context, int quality);
    [DllImport(CoreGraphics)] private static extern void CGContextDrawImage(IntPtr context, Rect rect, IntPtr image);
    [DllImport(CoreGraphics)] private static extern void CGContextRelease(IntPtr context);
    [DllImport(LibSystem)] private static extern IntPtr calloc(nint count, nint size);
    [DllImport(LibSystem)] private static extern void free(IntPtr memory);
}
