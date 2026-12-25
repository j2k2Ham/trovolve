using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Trovolve.Domain.Imaging;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Desktop.Imaging;

/// <summary>
/// Decodes pictures with Windows Imaging Component, which Windows has built in for JPEG, PNG, GIF, BMP and TIFF, and
/// which reads HEIC, WebP and AVIF once their free extensions are installed from the Microsoft Store. Where one is
/// missing, the picture is unreadable, and the message says which to install (<see cref="WindowsExtensions"/>).
/// Colours in a profile of their own are turned to standard ones by Trovolve (<see cref="ColourConversion"/>), as Windows'
/// own way sets a photo apart from its copies (docs/adr/0003).
/// </summary>
[SupportedOSPlatform("windows")]
[ExcludeFromCodeCoverage(Justification = "Calls Windows Imaging Component, which only Windows has: the picture decoders' tests run it on Windows, here and on GitHub's Windows machines, and its rule for missing extensions is tested everywhere.")]
public sealed class WicPictureDecoder : IPictureDecoder
{
    private static readonly Guid FactoryClass = new("317d06e8-5f24-433d-bdf7-79ce68d8abc2");
    private static readonly Guid Bgr24 = new("6fddc324-4e03-4bfe-b185-3d77768dc90c");
    // Pictures in a printer's four inks, at one and two bytes each, and with transparency.
    private static readonly HashSet<Guid> Inks =
    [
        new("6fddc324-4e03-4bfe-b185-3d77768dc91c"), new("6fddc324-4e03-4bfe-b185-3d77768dc91f"),
        new("6fddc324-4e03-4bfe-b185-3d77768dc92c"), new("6fddc324-4e03-4bfe-b185-3d77768dc92d"),
    ];
    private static readonly Guid VideoDecoders = new("d6c02d4b-6833-45b4-971a-05a4b04bab91");
    private static readonly Guid Video = new("73646976-0000-0010-8000-00aa00389b71");
    private static readonly Guid Hevc = new("43564548-0000-0010-8000-00aa00389b71");
    private const int ComponentNotFound = unchecked((int)0x88982F50);
    private const int UnsupportedOperation = unchecked((int)0x88982F81);
    private const int ComponentFailedToStart = unchecked((int)0x88982F8B);
    private const int ProfileContext = 1, Srgb = 1;
    private const short UnsignedShort = 18;

    // Whether HEVC Video Extensions are installed, asked of Media Foundation once, when a HEIC first fails.
    private static readonly Lazy<bool> HevcInstalled = new(AskForHevc);

    // Neither is "Windows", as pictures were recorded when Windows converted every colour: those are read again.
    private const string TrovolvesColours = "Windows, Trovolve's colours", WindowsColours = "Windows, its own colours";

    /// <inheritdoc />
    public IReadOnlyList<string> Names { get; } = [TrovolvesColours, WindowsColours];

    /// <inheritdoc />
    public Task<DecodedPicture> DecodeAsync(byte[] picture, PictureFormat format, CancellationToken ct)
        => Task.Run(() => Decode(picture, format), ct);

    private static DecodedPicture Decode(byte[] picture, PictureFormat format)
    {
        // Every object Windows made, let go of in the end whatever happens.
        var made = new List<object>();
        T Keep<T>(T thing) where T : class
        {
            made.Add(thing);
            return thing;
        }
        // A step that failed: what to install, where that explains it, or Windows' own words.
        void Check(int result, bool readerFound = true)
        {
            if (result >= 0) return;
            // Windows Server lists a reader for a format whose extension is missing, which then fails to start.
            if (result == ComponentFailedToStart && format is PictureFormat.WebP or PictureFormat.Avif) readerFound = false;
            // Windows' own error, its words and number, kept with the one Trovolve knows a picture it cannot read by.
            var windows = Marshal.GetExceptionForHR(result) ?? new COMException($"Windows could not read the picture (0x{result:X8}).", result);
            throw new UnreadableImageException(WindowsExtensions.Missing(format, readerFound, format != PictureFormat.Heic || HevcInstalled.Value) ?? windows.Message, windows);
        }

        var pinned = GCHandle.Alloc(picture, GCHandleType.Pinned);
        try
        {
            var factory = Keep((IWICImagingFactory)Activator.CreateInstance(Type.GetTypeFromCLSID(FactoryClass, throwOnError: true)!)!);
            Check(factory.CreateStream(out var stream));
            Keep(stream);
            Check(stream.InitializeFromMemory(pinned.AddrOfPinnedObject(), picture.Length));
            var found = factory.CreateDecoderFromStream(stream, IntPtr.Zero, 0, out var decoder);
            Check(found, readerFound: found != ComponentNotFound);
            Keep(decoder);
            Check(decoder.GetFrame(0, out var frame));
            Keep(frame);
            Check(frame.GetSize(out var width, out var height));
            // A picture claiming to be enormous is never drawn: it can only be unreadable.
            if (width > DecodedPicture.MaxEdge || height > DecodedPicture.MaxEdge)
                throw new UnreadableImageException($"The picture says it is {width:N0} × {height:N0} pixels, larger than any Trovolve reads.");
            if ((long)width * height * 3 > Array.MaxLength)
                throw new UnreadableImageException($"The picture says it is {width:N0} × {height:N0} pixels, more than any Trovolve reads.");

            var orientation = Orientation(frame, Keep);
            var sideways = orientation >= 5;
            var (across, down) = sideways ? (height, width) : (width, height);

            IWICBitmapSource Converted(IWICBitmapSource from, Guid format)
            {
                Check(factory.CreateFormatConverter(out var converter));
                Keep(converter);
                Check(converter.Initialize(from, ref format, 0, IntPtr.Zero, 0, 0));
                return (IWICBitmapSource)converter;
            }

            // Decoded whole and never reduced here: WIC's scaler, and a JPEG decoded at a fraction of its size, would give
            // the picture pixels of their own (PictureAnalyzer reduces every picture one way).
            Check(frame.GetPixelFormat(out var stored));
            var profile = format == PictureFormat.Png && !PngProfile.IsCarried(picture) ? null : Profile(factory, frame, Keep);
            // A picture in inks has no red, green and blue until its profile is applied, which only Windows does.
            var conversion = profile is null || Inks.Contains(stored) ? null : ColourConversion.From(profile.Value.Bytes);
            byte[] rgb;
            if (!Inks.Contains(stored) && (profile is null || conversion is not null))
            {
                rgb = Upright(Converted((IWICBitmapSource)frame, Bgr24));
                if (conversion is null || conversion.TryConvert(rgb, rgb)) return new DecodedPicture(across, down, rgb);
            }
            // Colours Trovolve cannot convert, which Windows may; where it cannot either, they stay as they are.
            rgb = Upright(ByWindows() ?? Converted((IWICBitmapSource)frame, Bgr24));
            return new DecodedPicture(across, down, rgb) { ReadBy = WindowsColours, MatchesByPixels = false };

            IWICBitmapSource? ByWindows()
            {
                if (profile?.Context is not { } carried || factory.CreateColorContext(out var standard) < 0) return null;
                Keep(standard);
                if (standard.InitializeFromExifColorSpace(Srgb) < 0 || factory.CreateColorTransformer(out var transform) < 0) return null;
                Keep(transform);
                // The transform takes inks as the picture stores them, and everything else in one of the forms it knows.
                var from = Inks.Contains(stored) ? (IWICBitmapSource)frame : Converted((IWICBitmapSource)frame, Bgr24);
                var bgr24 = Bgr24;
                return transform.Initialize(from, carried, standard, ref bgr24) < 0 ? null : (IWICBitmapSource)transform;
            }

            // The picture's pixels the right way up: red, green and blue.
            byte[] Upright(IWICBitmapSource source)
            {
                if (orientation != 1)
                {
                    Check(factory.CreateBitmapFlipRotator(out var rotator));
                    Keep(rotator);
                    Check(rotator.Initialize(source, Transform(orientation)));
                    source = (IWICBitmapSource)rotator;
                }
                var read = new byte[across * down * 3];
                var pixels = GCHandle.Alloc(read, GCHandleType.Pinned);
                try { Check(source.CopyPixels(IntPtr.Zero, across * 3, read.Length, pixels.AddrOfPinnedObject())); }
                finally { pixels.Free(); }
                // Windows hands back blue, green, red.
                for (var i = 0; i < read.Length; i += 3) (read[i], read[i + 2]) = (read[i + 2], read[i]);
                return read;
            }
        }
        finally
        {
            pinned.Free();
            for (var i = made.Count - 1; i >= 0; i--) Marshal.ReleaseComObject(made[i]);
        }
    }

    // How to turn the picture the right way up, from the photo's orientation (1 to 8, as EXIF numbers it); 1 when it says none.
    private static int Orientation(IWICBitmapFrameDecode frame, Func<IWICMetadataQueryReader, IWICMetadataQueryReader> keep)
    {
        if (frame.GetMetadataQueryReader(out var reader) < 0) return 1;
        keep(reader);
        var value = new PropVariant();
        try
        {
            return reader.GetMetadataByName("System.Photo.Orientation", ref value) >= 0 && value.Type == UnsignedShort && value.Number is >= 1 and <= 8 ? value.Number : 1;
        }
        finally
        {
            PropVariantClear(ref value);
        }
    }

    // Windows' rotation and flip for each orientation. Windows flips first, then turns clockwise, so a picture to be
    // turned a quarter and mirrored (5 and 7) is mirrored and turned the other way.
    private static int Transform(int orientation) => orientation switch
    {
        2 => 8,
        3 => 2,
        4 => 16,
        5 => 3 | 8,
        6 => 1,
        7 => 1 | 8,
        8 => 3,
        _ => 0,
    };

    // The colour profile the picture carries, as Windows holds it and as its bytes; null when it carries none. A camera's
    // note that its colours are Adobe RGB, with no profile, is not one: every decoder reads such a picture as its numbers.
    // One Windows cannot hand over is a damaged one, of no bytes: taken for none, the picture would be compared by colours
    // it does not have.
    private static (IWICColorContext? Context, byte[] Bytes)? Profile(IWICImagingFactory factory, IWICBitmapFrameDecode frame, Func<object, object> keep)
    {
        (IWICColorContext?, byte[]) damaged = (null, []);
        var asked = frame.GetColorContexts(0, null, out var count);
        // A format that has no profiles says it has none, or that it cannot be asked.
        if (asked == UnsupportedOperation || (asked >= 0 && count == 0)) return null;
        if (asked < 0) return damaged;
        var contexts = new IWICColorContext[count];
        for (var i = 0; i < count; i++)
        {
            if (factory.CreateColorContext(out var context) < 0) return damaged;
            contexts[i] = (IWICColorContext)keep(context);
        }
        if (frame.GetColorContexts(count, contexts, out _) < 0) return damaged;
        var carried = contexts.FirstOrDefault(c => c.GetContextType(out var type) >= 0 && type == ProfileContext);
        if (carried is null) return null;
        if (carried.GetProfileBytes(0, IntPtr.Zero, out var size) < 0) return damaged;
        var bytes = new byte[size];
        var pinned = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        try { return carried.GetProfileBytes(size, pinned.AddrOfPinnedObject(), out _) < 0 ? damaged : (carried, bytes); }
        finally { pinned.Free(); }
    }

    // Whether Media Foundation has an HEVC decoder, which HEVC Video Extensions bring: Windows reads HEIC with it.
    private static bool AskForHevc()
    {
        var wanted = new TypeInfo { Major = Video, Minor = Hevc };
        if (MFTEnumEx(VideoDecoders, 0x3F, ref wanted, IntPtr.Zero, out var found, out var count) < 0) return false;
        for (var i = 0; i < count; i++) Marshal.Release(Marshal.ReadIntPtr(found, i * IntPtr.Size));
        Marshal.FreeCoTaskMem(found);
        return count > 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TypeInfo
    {
        public Guid Major;
        public Guid Minor;
    }

    [DllImport("mfplat.dll", ExactSpelling = true)]
    private static extern int MFTEnumEx(Guid category, int flags, ref TypeInfo input, IntPtr output, out IntPtr activates, out int count);

    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern int PropVariantClear(ref PropVariant value);
}
