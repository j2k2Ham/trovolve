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
    // NV12 with every level used ("420f"), the numbers as an iPhone codes them.
    private const int Nv12 = 0x34323066;
    private const int Utf8 = 0x08000100, Int32Number = 3;

    /// <inheritdoc />
    public IEnumerable<HevcPicture> Decode(IEnumerable<HevcImage> images, CancellationToken ct)
    {
        byte[]? told = null;
        IntPtr format = 0, session = 0;
        HevcPicture? decoded = null;
        var failure = 0;
        // An error must not leave through the Mac's own code, which calls this: it is thrown once that has returned.
        ExceptionDispatchInfo? error = null;
        // Kept in a variable for as long as the session may call it.
        Decompressed hand = (_, _, status, _, picture, _, _) =>
        {
            failure = status;
            try { if (status == 0) decoded = Copied(picture); }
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
                    told = image.ParameterSets;
                    format = Format(told);
                    session = Session(format, ref handed);
                }
                decoded = null;
                DecodeOne(session, format, image.Picture);
                error?.Throw();
                Check(failure);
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

    private static IntPtr Session(IntPtr format, ref CallbackRecord handed)
    {
        var library = NativeLibrary.Load(CoreFoundation);
        var kind = Nv12;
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

    private static HevcPicture Copied(IntPtr picture)
    {
        Check(CVPixelBufferLockBaseAddress(picture, 1));
        try
        {
            // The Mac keeps the two apart, each with rows of its own length: here they follow one another, all of one length.
            int width = (int)CVPixelBufferGetWidth(picture), height = (int)CVPixelBufferGetHeight(picture), row = (width + 1) / 2 * 2, down = (height + 1) / 2;
            var samples = new byte[row * (height + down)];
            for (var y = 0; y < height + down; y++)
            {
                var (plane, line) = y < height ? (0, y) : (1, y - height);
                Marshal.Copy(CVPixelBufferGetBaseAddressOfPlane(picture, plane) + line * CVPixelBufferGetBytesPerRowOfPlane(picture, plane), samples, y * row, plane == 0 ? width : row);
            }
            return HevcPicture.FromNv12(width, height, samples);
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
    [DllImport(CoreFoundation)] private static extern void CFRelease(IntPtr thing);
    [DllImport(CoreMedia)] private static extern int CMVideoFormatDescriptionCreateFromHEVCParameterSets(IntPtr allocator, nint count, IntPtr[] sets, nint[] sizes, int lengthSize, IntPtr extensions, out IntPtr format);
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
