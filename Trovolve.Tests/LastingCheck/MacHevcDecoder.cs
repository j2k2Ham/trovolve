using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Trovolve.Domain.Services;

namespace Trovolve.Tests.LastingCheck;

/// <summary>
/// A Mac's own HEVC decoder (VideoToolbox), for the tests alone: it stands in for Windows' where there is a Mac and no
/// Windows PC, as every HEVC decoder has to give the same samples, so that Trovolve's HEIF reader is held to the
/// yardstick on real photos there too. The program on a Mac reads HEIC with ImageIO.
/// </summary>
[SupportedOSPlatform("macos")]
internal sealed class MacHevcDecoder : IHevcDecoder
{
    private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const string CoreMedia = "/System/Library/Frameworks/CoreMedia.framework/CoreMedia";
    private const string CoreVideo = "/System/Library/Frameworks/CoreVideo.framework/CoreVideo";
    private const string VideoToolbox = "/System/Library/Frameworks/VideoToolbox.framework/VideoToolbox";
    // How each kind of numbers is handed back: brightness, then both numbers of colour side by side. Each has a name for
    // every level used ("420f", "xf20") and one for video's narrower range ("420v", "x420"): asked for the other than the
    // picture's own, the Mac stretches the numbers, which are Trovolve's to make into colours.
    private static readonly Dictionary<HevcSamples, (int Full, int Narrow)> Kinds = new()
    {
        [new(ChromaSampling.TwoByTwo, 8)] = (0x34323066, 0x34323076),
        [new(ChromaSampling.TwoByTwo, 10)] = (0x78663230, 0x78343230),
        [new(ChromaSampling.TwoAcross, 8)] = (0x34323266, 0x34323276),
        [new(ChromaSampling.TwoAcross, 10)] = (0x78663232, 0x78343232),
        [new(ChromaSampling.EachPixel, 8)] = (0x34343466, 0x34343476),
        [new(ChromaSampling.EachPixel, 10)] = (0x78663434, 0x78343434),
    };
    private const int Utf8 = 0x08000100, Int32Number = 3;

    /// <inheritdoc />
    public IEnumerable<HevcPicture> Decode(IEnumerable<HevcImage> images, CancellationToken ct)
    {
        byte[]? told = null;
        var samples = HevcSamples.Usual;
        IntPtr format = 0, session = 0;
        HevcPicture? decoded = null;
        var failure = 0;
        // An error must not leave through the Mac's own code, which calls this: it is thrown once that has returned.
        ExceptionDispatchInfo? error = null;
        // Kept in a variable for as long as the session may call it.
        Decompressed hand = (_, _, status, _, picture, _, _) =>
        {
            failure = status;
            try { if (status == 0) decoded = Copied(picture, samples); }
            catch (UnreadableImageException ex) { error = ExceptionDispatchInfo.Capture(ex); }
        };
        var handed = new CallbackRecord { Hand = Marshal.GetFunctionPointerForDelegate(hand) };
        try
        {
            foreach (var image in images)
            {
                ct.ThrowIfCancellationRequested();
                if (told is null || !told.AsSpan().SequenceEqual(image.ParameterSets))
                {
                    Release(ref session, ref format);
                    (told, samples) = (image.ParameterSets, image.Samples);
                    format = Format(told);
                    session = Session(format, samples, ref handed);
                }
                // GitHub's virtual Mac refuses a picture now and then, another each time, among the thousands of the
                // stand-in set, and twice running where it is asked again at once. So each is asked for twice more, a second
                // and then three later, of a decoder made afresh; one refused every time is unreadable.
                for (var tried = 1; ; tried++)
                {
                    (decoded, failure, error) = (null, 0, null);
                    try
                    {
                        DecodeOne(session, format, image.Picture);
                        error?.Throw();
                        Check(failure);
                        break;
                    }
                    catch (UnreadableImageException) when (tried < 3)
                    {
                        ct.WaitHandle.WaitOne(TimeSpan.FromSeconds(tried * 2 - 1));
                        ct.ThrowIfCancellationRequested();
                        Release(ref session, ref format);
                        format = Format(image.ParameterSets);
                        session = Session(format, samples, ref handed);
                    }
                }
                yield return decoded ?? throw new UnreadableImageException("The Mac handed back no picture.");
            }
        }
        finally
        {
            Release(ref session, ref format);
            GC.KeepAlive(hand);
        }
    }

    private static void Release(ref IntPtr session, ref IntPtr format)
    {
        if (session != 0)
        {
            VTDecompressionSessionInvalidate(session);
            CFRelease(session);
        }
        if (format != 0) CFRelease(format);
        session = format = 0;
    }

    private static IntPtr Format(byte[] parameterSets)
    {
        // What a decoder has to know: the kinds 32 to 34. A file may hold notes beside them, which this call refuses.
        var parts = Parts(parameterSets).Where(p => (p[0] >> 1 & 63) is >= 32 and <= 34).Select(p => GCHandle.Alloc(p, GCHandleType.Pinned)).ToList();
        try
        {
            Check(CMVideoFormatDescriptionCreateFromHEVCParameterSets(0, parts.Count, [.. parts.Select(p => p.AddrOfPinnedObject())],
                [.. parts.Select(p => (nint)((byte[])p.Target!).Length)], 4, 0, out var format));
            return format;
        }
        finally { parts.ForEach(p => p.Free()); }
    }

    // As the Mac understood what the picture says of itself; it says nothing of one in video's range.
    private static bool IsFullRange(IntPtr format)
    {
        var key = CFStringCreateWithCString(0, "FullRangeVideo", Utf8);
        try { return CMFormatDescriptionGetExtension(format, key) is var said && said != 0 && CFBooleanGetValue(said) != 0; }
        finally { CFRelease(key); }
    }

    private static IntPtr Session(IntPtr format, HevcSamples samples, ref CallbackRecord handed)
    {
        var library = NativeLibrary.Load(CoreFoundation);
        var kind = IsFullRange(format) ? Kinds[samples].Full : Kinds[samples].Narrow;
        IntPtr key = CFStringCreateWithCString(0, "PixelFormatType", Utf8), number = CFNumberCreate(0, Int32Number, ref kind);
        var wanted = CFDictionaryCreate(0, [key], [number], 1, NativeLibrary.GetExport(library, "kCFTypeDictionaryKeyCallBacks"), NativeLibrary.GetExport(library, "kCFTypeDictionaryValueCallBacks"));
        try
        {
            Check(VTDecompressionSessionCreate(0, format, 0, wanted, ref handed, out var session));
            return session;
        }
        finally
        {
            CFRelease(wanted);
            CFRelease(number);
            CFRelease(key);
        }
    }

    // One coded picture, each of its parts after its length, as a Mac takes them. The Mac calls back before this returns.
    private static void DecodeOne(IntPtr session, IntPtr format, byte[] coded)
    {
        byte[] sized = [.. Parts(coded).SelectMany(p => (byte[])[(byte)(p.Length >> 24), (byte)(p.Length >> 16), (byte)(p.Length >> 8), (byte)p.Length, .. p])];
        var pinned = GCHandle.Alloc(sized, GCHandleType.Pinned);
        IntPtr block = 0, sample = 0;
        try
        {
            var library = NativeLibrary.Load(CoreFoundation);
            var leftAlone = Marshal.ReadIntPtr(NativeLibrary.GetExport(library, "kCFAllocatorNull"));
            Check(CMBlockBufferCreateWithMemoryBlock(0, pinned.AddrOfPinnedObject(), sized.Length, leftAlone, 0, 0, sized.Length, 0, out block));
            nint size = sized.Length;
            Check(CMSampleBufferCreateReady(0, block, format, 1, 0, 0, 1, ref size, out sample));
            Check(VTDecompressionSessionDecodeFrame(session, sample, 0, 0, out _));
            Check(VTDecompressionSessionWaitForAsynchronousFrames(session));
        }
        finally
        {
            if (sample != 0) CFRelease(sample);
            if (block != 0) CFRelease(block);
            pinned.Free();
        }
    }

    private static HevcPicture Copied(IntPtr picture, HevcSamples samples)
    {
        Check(CVPixelBufferLockBaseAddress(picture, 1));
        try
        {
            // The Mac keeps the two apart, each with rows of its own length: here they follow one another, all of one length.
            int width = (int)CVPixelBufferGetWidth(picture), height = (int)CVPixelBufferGetHeight(picture);
            int down = samples.Down(height), colours = samples.Across(width) * 2 * samples.Bytes, row = Math.Max(width * samples.Bytes, colours);
            var numbers = new byte[row * (height + down)];
            for (var y = 0; y < height + down; y++)
            {
                var (plane, line) = y < height ? (0, y) : (1, y - height);
                Marshal.Copy(CVPixelBufferGetBaseAddressOfPlane(picture, plane) + line * CVPixelBufferGetBytesPerRowOfPlane(picture, plane), numbers, y * row, plane == 0 ? width * samples.Bytes : colours);
            }
            return HevcPicture.FromPlanes(width, height, samples, numbers, row);
        }
        finally { _ = CVPixelBufferUnlockBaseAddress(picture, 1); }
    }

    // The parts between start codes, which never appear within one.
    private static List<byte[]> Parts(byte[] coded)
    {
        var parts = new List<byte[]>();
        ReadOnlySpan<byte> code = [0, 0, 0, 1];
        for (var left = coded.AsSpan(4); ;)
        {
            var end = left.IndexOf(code);
            parts.Add((end < 0 ? left : left[..end]).ToArray());
            if (end < 0) return parts;
            left = left[(end + 4)..];
        }
    }

    private static void Check(int status)
    {
        if (status != 0) throw new UnreadableImageException($"The Mac could not decode the picture ({status}).");
    }

    private delegate void Decompressed(IntPtr mine, IntPtr frames, int status, uint notes, IntPtr picture, Time at, Time lasting);

    [StructLayout(LayoutKind.Sequential)]
    private struct CallbackRecord
    {
        public IntPtr Hand;
        public IntPtr Mine;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct Time
    {
        public long Value;
        public int Scale;
        public uint Flags;
        public long Epoch;
    }

    [DllImport(CoreFoundation)] private static extern IntPtr CFStringCreateWithCString(IntPtr allocator, [MarshalAs(UnmanagedType.LPUTF8Str)] string text, int encoding);
    [DllImport(CoreFoundation)] private static extern IntPtr CFNumberCreate(IntPtr allocator, nint type, ref int value);
    [DllImport(CoreFoundation)] private static extern IntPtr CFDictionaryCreate(IntPtr allocator, IntPtr[] keys, IntPtr[] values, nint count, IntPtr keyCallbacks, IntPtr valueCallbacks);
    [DllImport(CoreFoundation)] private static extern byte CFBooleanGetValue(IntPtr said);
    [DllImport(CoreFoundation)] private static extern void CFRelease(IntPtr thing);
    [DllImport(CoreMedia)] private static extern int CMVideoFormatDescriptionCreateFromHEVCParameterSets(IntPtr allocator, nint count, IntPtr[] sets, nint[] sizes, int lengthSize, IntPtr extensions, out IntPtr format);
    [DllImport(CoreMedia)] private static extern IntPtr CMFormatDescriptionGetExtension(IntPtr format, IntPtr key);
    [DllImport(CoreMedia)] private static extern int CMBlockBufferCreateWithMemoryBlock(IntPtr allocator, IntPtr memory, nint length, IntPtr memoryAllocator, IntPtr source, nint offset, nint dataLength, uint flags, out IntPtr block);
    [DllImport(CoreMedia)] private static extern int CMSampleBufferCreateReady(IntPtr allocator, IntPtr block, IntPtr format, nint samples, nint timings, IntPtr timing, nint sizes, ref nint size, out IntPtr sample);
    [DllImport(VideoToolbox)] private static extern int VTDecompressionSessionCreate(IntPtr allocator, IntPtr format, IntPtr decoder, IntPtr wanted, ref CallbackRecord hand, out IntPtr session);
    [DllImport(VideoToolbox)] private static extern int VTDecompressionSessionDecodeFrame(IntPtr session, IntPtr sample, uint flags, IntPtr frame, out uint notes);
    [DllImport(VideoToolbox)] private static extern int VTDecompressionSessionWaitForAsynchronousFrames(IntPtr session);
    [DllImport(VideoToolbox)] private static extern void VTDecompressionSessionInvalidate(IntPtr session);
    [DllImport(CoreVideo)] private static extern int CVPixelBufferLockBaseAddress(IntPtr picture, ulong flags);
    [DllImport(CoreVideo)] private static extern int CVPixelBufferUnlockBaseAddress(IntPtr picture, ulong flags);
    [DllImport(CoreVideo)] private static extern nint CVPixelBufferGetWidth(IntPtr picture);
    [DllImport(CoreVideo)] private static extern nint CVPixelBufferGetHeight(IntPtr picture);
    [DllImport(CoreVideo)] private static extern IntPtr CVPixelBufferGetBaseAddressOfPlane(IntPtr picture, nint plane);
    [DllImport(CoreVideo)] private static extern nint CVPixelBufferGetBytesPerRowOfPlane(IntPtr picture, nint plane);
}
