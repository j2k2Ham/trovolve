using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Desktop.Imaging;

/// <summary>
/// Windows' own HEVC decoder, which HEVC Video Extensions bring, asked through Media Foundation for the bare samples of
/// each picture: what Windows makes of them itself sets a HEIC apart from its JPEG (docs/adr/0003).
/// </summary>
[SupportedOSPlatform("windows")]
[ExcludeFromCodeCoverage(Justification = "Calls Media Foundation, which only Windows has: the lasting check runs it on GitHub's Windows 11 machine, on every HEIC of the stand-in set. All that is decided about what it hands back is in HeifReader, tested everywhere.")]
public sealed class MediaFoundationHevcDecoder : IHevcDecoder
{
    private static readonly Guid VideoDecoders = new("d6c02d4b-6833-45b4-971a-05a4b04bab91");
    private static readonly Guid Video = new("73646976-0000-0010-8000-00aa00389b71");
    private static readonly Guid Hevc = new("43564548-0000-0010-8000-00aa00389b71");
    // Brightness for every pixel, then both numbers of colour side by side for each two by two.
    private static readonly Guid Nv12 = new("3231564e-0000-0010-8000-00aa00389b71");
    private static readonly Guid MajorType = new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
    private static readonly Guid Subtype = new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
    private static readonly Guid FrameSize = new("1652c33d-d6b2-4012-b834-72030849a37d");

    private const int Version = 0x00020070, WithoutNetwork = 1;
    // One that answers as it is called (synchronous), Windows' own or an app's, the likeliest first: the one in software,
    // which gives every PC the same samples and needs no graphics device.
    private const int Synchronous = 0x1, FromApps = 0x10, Sorted = 0x40;
    private const int Flush = 0, Drain = 1, BeginStreaming = 0x10000000, StartOfStream = 0x10000003;
    private const int NeedsMoreInput = unchecked((int)0xC00D6D72), StreamChanged = unchecked((int)0xC00D6D61);
    // For one picture: that its size is known, the picture, and that there is no more. A decoder that never ends is let go.
    private const int MostAnswers = 16;
    // A second, in Media Foundation's steps.
    private const long Second = 10_000_000;

    // Media Foundation, started once for the whole program. A Windows sold without media features (N) has none.
    private static readonly Lazy<bool> Started = new(() =>
    {
        try { return MFStartup(Version, WithoutNetwork) >= 0; }
        catch (DllNotFoundException) { return false; }
    });

    /// <summary>Whether HEVC Video Extensions are installed.</summary>
    public static bool IsInstalled
    {
        get
        {
            var decoders = Decoders();
            decoders.ForEach(d => Marshal.ReleaseComObject(d));
            return decoders.Count > 0;
        }
    }

    /// <inheritdoc />
    public IEnumerable<HevcPicture> Decode(IEnumerable<HevcImage> images, CancellationToken ct)
    {
        IMFTransform? decoder = null;
        var index = 0;
        try
        {
            foreach (var image in images)
            {
                ct.ThrowIfCancellationRequested();
                decoder ??= Start(image);
                yield return One(decoder, image, index++);
            }
        }
        finally
        {
            if (decoder is not null) Marshal.ReleaseComObject(decoder);
        }
    }

    private static List<IMFActivate> Decoders()
    {
        if (!Started.Value) return [];
        var wanted = new RegisteredType { Major = Video, Minor = Hevc };
        if (MFTEnumEx(VideoDecoders, Synchronous | FromApps | Sorted, ref wanted, IntPtr.Zero, out var found, out var count) < 0) return [];
        var decoders = new List<IMFActivate>(count);
        for (var i = 0; i < count; i++)
        {
            var one = Marshal.ReadIntPtr(found, i * IntPtr.Size);
            decoders.Add((IMFActivate)Marshal.GetObjectForIUnknown(one));
            Marshal.Release(one);
        }
        Marshal.FreeCoTaskMem(found);
        return decoders;
    }

    // The decoder, told what it is to be given.
    private static IMFTransform Start(HevcImage first)
    {
        var decoders = Decoders();
        try
        {
            if (decoders.Count == 0) throw new UnreadableImageException(WindowsExtensions.Missing(PictureFormat.Heic, readerFound: true, hevcInstalled: false)!);
            var type = typeof(IMFTransform).GUID;
            Check(decoders[0].ActivateObject(ref type, out var decoder));
            var ready = false;
            try
            {
                Check(MFCreateMediaType(out var input));
                try
                {
                    Guid major = MajorType, video = Video, minor = Subtype, hevc = Hevc, size = FrameSize;
                    Check(input.SetGUID(ref major, ref video));
                    Check(input.SetGUID(ref minor, ref hevc));
                    Check(input.SetUINT64(ref size, (ulong)first.Width << 32 | (uint)first.Height));
                    Check(decoder.SetInputType(0, input, 0));
                }
                finally { Marshal.ReleaseComObject(input); }
                AskForNv12(decoder);
                Check(decoder.ProcessMessage(BeginStreaming, IntPtr.Zero));
                ready = true;
                return decoder;
            }
            finally
            {
                if (!ready) Marshal.ReleaseComObject(decoder);
            }
        }
        finally { decoders.ForEach(d => Marshal.ReleaseComObject(d)); }
    }

    private static void AskForNv12(IMFTransform decoder)
    {
        for (var i = 0; ; i++)
        {
            // Past the last kind it can give, this fails: then it has no NV12.
            Check(decoder.GetOutputAvailableType(0, i, out var type));
            try
            {
                var minor = Subtype;
                Check(type.GetGUID(ref minor, out var kind));
                if (kind != Nv12) continue;
                Check(decoder.SetOutputType(0, type, 0));
                return;
            }
            finally { Marshal.ReleaseComObject(type); }
        }
    }

    private static HevcPicture One(IMFTransform decoder, HevcImage image, int index)
    {
        Check(decoder.ProcessMessage(StartOfStream, IntPtr.Zero));
        var (sample, buffer) = Sample(image.ParameterSets.Length + image.Picture.Length);
        try
        {
            Check(buffer.Lock(out var bytes, out _, out _));
            Marshal.Copy(image.ParameterSets, 0, bytes, image.ParameterSets.Length);
            Marshal.Copy(image.Picture, 0, bytes + image.ParameterSets.Length, image.Picture.Length);
            Check(buffer.Unlock());
            Check(buffer.SetCurrentLength(image.ParameterSets.Length + image.Picture.Length));
            // Each at a time of its own: a second picture at the same time gives nothing.
            Check(sample.SetSampleTime(index * Second));
            Check(sample.SetSampleDuration(Second));
            Check(decoder.ProcessInput(0, sample, 0));
        }
        finally
        {
            Marshal.ReleaseComObject(buffer);
            Marshal.ReleaseComObject(sample);
        }
        Check(decoder.ProcessMessage(Drain, IntPtr.Zero));
        // Everything out, until it asks for more: only then does it take the next picture.
        HevcPicture? picture = null;
        for (var more = MostAnswers; more > 0 && Next(decoder, ref picture); more--) { }
        Check(decoder.ProcessMessage(Flush, IntPtr.Zero));
        return picture ?? throw new UnreadableImageException("Windows' HEVC decoder handed back no picture.");
    }

    // Takes what the decoder has ready, keeping the first picture; false once it has nothing more.
    private static bool Next(IMFTransform decoder, ref HevcPicture? picture)
    {
        Check(decoder.GetOutputStreamInfo(0, out var info));
        var (sample, buffer) = Sample(info.Size);
        var held = Marshal.GetComInterfaceForObject(sample, typeof(IMFSample));
        try
        {
            var output = new OutputDataBuffer { Sample = held };
            var result = decoder.ProcessOutput(0, 1, ref output, out _);
            if (output.Events != IntPtr.Zero) Marshal.Release(output.Events);
            if (result == NeedsMoreInput) return false;
            // Said once the decoder has read the picture's true size.
            if (result == StreamChanged) AskForNv12(decoder);
            else
            {
                Check(result);
                picture ??= Read(decoder, sample);
            }
            return true;
        }
        finally
        {
            Marshal.Release(held);
            Marshal.ReleaseComObject(buffer);
            Marshal.ReleaseComObject(sample);
        }
    }

    private static HevcPicture Read(IMFTransform decoder, IMFSample sample)
    {
        Check(decoder.GetOutputCurrentType(0, out var type));
        int width, height;
        try
        {
            var key = FrameSize;
            Check(type.GetUINT64(ref key, out var size));
            (width, height) = ((int)(size >> 32), (int)(uint)size);
        }
        finally { Marshal.ReleaseComObject(type); }

        Check(sample.ConvertToContiguousBuffer(out var whole));
        try
        {
            Check(whole.Lock(out var bytes, out _, out var length));
            try
            {
                // Rows may be longer than the picture is wide; the colours, half as many rows, follow the brightness.
                int across = (width + 1) / 2, down = (height + 1) / 2;
                var row = height > 0 ? (int)((long)length * 2 / (3L * height)) : 0;
                if (width <= 0 || row < across * 2 || (long)row * (height + down) > length) throw new UnreadableImageException("Windows' HEVC decoder handed back less than a picture.");
                byte[] luma = new byte[width * height], cb = new byte[across * down], cr = new byte[across * down], both = new byte[across * 2];
                for (var y = 0; y < height; y++) Marshal.Copy(bytes + y * row, luma, y * width, width);
                for (var y = 0; y < down; y++)
                {
                    Marshal.Copy(bytes + (height + y) * row, both, 0, both.Length);
                    for (var x = 0; x < across; x++) (cb[y * across + x], cr[y * across + x]) = (both[x * 2], both[x * 2 + 1]);
                }
                return new HevcPicture(width, height, luma, cb, cr);
            }
            finally { _ = whole.Unlock(); }
        }
        finally { Marshal.ReleaseComObject(whole); }
    }

    // Memory for so many bytes, as Media Foundation passes it about.
    private static (IMFSample Sample, IMFMediaBuffer Buffer) Sample(int size)
    {
        Check(MFCreateMemoryBuffer(size, out var buffer));
        Check(MFCreateSample(out var sample));
        Check(sample.AddBuffer(buffer));
        return (sample, buffer);
    }

    private static void Check(int result)
    {
        if (result >= 0) return;
        var windows = Marshal.GetExceptionForHR(result) ?? new COMException("Windows could not decode the picture.", result);
        throw new UnreadableImageException($"Windows' HEVC decoder could not decode the picture (0x{result:X8}).", windows);
    }

    [DllImport("mfplat.dll", ExactSpelling = true)] private static extern int MFStartup(int version, int flags);
    [DllImport("mfplat.dll", ExactSpelling = true)] private static extern int MFTEnumEx(Guid category, int flags, ref RegisteredType input, IntPtr output, out IntPtr activates, out int count);
    [DllImport("mfplat.dll", ExactSpelling = true)] private static extern int MFCreateMediaType(out IMFMediaType type);
    [DllImport("mfplat.dll", ExactSpelling = true)] private static extern int MFCreateSample(out IMFSample sample);
    [DllImport("mfplat.dll", ExactSpelling = true)] private static extern int MFCreateMemoryBuffer(int size, out IMFMediaBuffer buffer);
}
