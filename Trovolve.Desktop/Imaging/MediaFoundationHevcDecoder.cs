using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Trovolve.Domain.Services;

namespace Trovolve.Desktop.Imaging;

/// <summary>
/// Windows' own HEVC decoder, which HEVC Video Extensions bring, asked through Media Foundation for the bare samples of
/// each picture: what Windows makes of them itself sets a HEIC apart from its JPEG (docs/adr/0003).
/// </summary>
[SupportedOSPlatform("windows")]
[ExcludeFromCodeCoverage(Justification = "Calls Media Foundation, which only Windows has: the lasting check runs it on GitHub's Windows 11 machine, on every HEIC of the stand-in set. What it hands back is taken apart and checked in HevcPicture and HeifReader, tested everywhere.")]
public sealed class MediaFoundationHevcDecoder : IHevcDecoder
{
    private static readonly Guid VideoDecoders = new("d6c02d4b-6833-45b4-971a-05a4b04bab91");
    private static readonly Guid Video = new("73646976-0000-0010-8000-00aa00389b71");
    private static readonly Guid Hevc = new("43564548-0000-0010-8000-00aa00389b71");
    // How each kind of numbers is handed back whole. Only 4:2:0 has its colours after its brightness (NV12, and P010 in ten
    // bits); the rest have them beside each pixel or each two (YUY2 and Y210, AYUV and Y410). Windows offers every one of
    // them for any picture, and makes the numbers into the kind asked for, so it has to be the picture's own.
    private static readonly Dictionary<HevcSamples, Guid> Kinds = new()
    {
        [new(ChromaSampling.TwoByTwo, 8)] = new("3231564e-0000-0010-8000-00aa00389b71"),
        [new(ChromaSampling.TwoByTwo, 10)] = new("30313050-0000-0010-8000-00aa00389b71"),
        [new(ChromaSampling.TwoAcross, 8)] = new("32595559-0000-0010-8000-00aa00389b71"),
        [new(ChromaSampling.TwoAcross, 10)] = new("30313259-0000-0010-8000-00aa00389b71"),
        [new(ChromaSampling.EachPixel, 8)] = new("56555941-0000-0010-8000-00aa00389b71"),
        [new(ChromaSampling.EachPixel, 10)] = new("30313459-0000-0010-8000-00aa00389b71"),
    };
    private static readonly Guid MajorType = new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
    private static readonly Guid Subtype = new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
    private static readonly Guid FrameSize = new("1652c33d-d6b2-4012-b834-72030849a37d");
    private static readonly Guid RowLength = new("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");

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

    // Media Foundation, started once for the whole program. A Windows sold without media features (N) has none, or one
    // that starts nothing.
    private static readonly Lazy<bool> Started = new(() =>
    {
        try { return MFStartup(Version, WithoutNetwork) >= 0; }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { return false; }
    });

    // Looked for once for every decoder there is, as Windows has one answer for them all.
    private static readonly MissingPart LookedFor = new(new HevcExtensions(() => Started.Value, IsListed, () => WindowsPackages.HevcVideoExtensions.Any(WindowsPackages.IsInstalled)).Missing, TimeProvider.System);

    /// <summary>Looks at once for what is missing, so that an extension installed from now on is known to be new.</summary>
    public MediaFoundationHevcDecoder() => _ = LookedFor.Now;

    /// <inheritdoc />
    public SystemPart? Missing => LookedFor.Now;

    // Media Foundation's own list of decoders is what a photo is decoded by.
    private static bool IsListed()
    {
        var decoders = Decoders();
        decoders.ForEach(d => Marshal.ReleaseComObject(d));
        return decoders.Count > 0;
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
        try
        {
            for (var i = 0; i < count; i++)
            {
                var one = Marshal.ReadIntPtr(found, i * IntPtr.Size);
                try { decoders.Add((IMFActivate)Marshal.GetObjectForIUnknown(one)); }
                finally { Marshal.Release(one); }
            }
            return decoders;
        }
        finally { Marshal.FreeCoTaskMem(found); }
    }

    // The decoder, told what it is to be given.
    private static IMFTransform Start(HevcImage first)
    {
        var decoders = Decoders();
        try
        {
            if (decoders.Count == 0) throw new WaitingPictureException(LookedFor.Now ?? SystemPart.HevcVideoExtensions);
            var type = typeof(IMFTransform).GUID;
            // One listed that does not start, as one just installed may not, says nothing against the photo: it goes on waiting.
            var started = decoders[0].ActivateObject(ref type, out var decoder);
            if (started < 0) throw new WaitingPictureException(SystemPart.TrovolveOpenedAgain, Marshal.GetExceptionForHR(started));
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
                AskFor(first.Samples, decoder);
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

    private static void AskFor(HevcSamples samples, IMFTransform decoder)
    {
        var wanted = Kinds[samples];
        for (var i = 0; ; i++)
        {
            // Past the last kind it can give, this fails: then it has not the one asked for.
            Check(decoder.GetOutputAvailableType(0, i, out var type));
            try
            {
                var minor = Subtype;
                Check(type.GetGUID(ref minor, out var kind));
                if (kind != wanted) continue;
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
            try
            {
                Marshal.Copy(image.ParameterSets, 0, bytes, image.ParameterSets.Length);
                Marshal.Copy(image.Picture, 0, bytes + image.ParameterSets.Length, image.Picture.Length);
            }
            finally { _ = buffer.Unlock(); }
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
        for (var more = MostAnswers; more > 0 && Next(decoder, image.Samples, ref picture); more--) { }
        Check(decoder.ProcessMessage(Flush, IntPtr.Zero));
        return picture ?? throw new UnreadableImageException("Windows' HEVC decoder handed back no picture.");
    }

    // Takes what the decoder has ready, keeping the first picture; false once it has nothing more.
    private static bool Next(IMFTransform decoder, HevcSamples samples, ref HevcPicture? picture)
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
            if (result == StreamChanged) AskFor(samples, decoder);
            else
            {
                Check(result);
                picture ??= Read(decoder, samples, sample);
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

    private static HevcPicture Read(IMFTransform decoder, HevcSamples samples, IMFSample sample)
    {
        Check(decoder.GetOutputCurrentType(0, out var type));
        int width, height, row;
        try
        {
            var key = FrameSize;
            Check(type.GetUINT64(ref key, out var size));
            (width, height) = ((int)(size >> 32), (int)(uint)size);
            key = RowLength;
            // It may not say; and it is negative for a picture whose last row comes first, which no decoder hands back.
            row = type.GetUINT32(ref key, out var length) >= 0 ? length : 0;
        }
        finally { Marshal.ReleaseComObject(type); }

        Check(sample.ConvertToContiguousBuffer(out var whole));
        try
        {
            Check(whole.Lock(out var bytes, out _, out var length));
            try
            {
                var numbers = new byte[length];
                Marshal.Copy(bytes, numbers, 0, length);
                return samples.Chroma == ChromaSampling.TwoByTwo
                    ? HevcPicture.FromPlanes(width, height, samples, numbers, row)
                    : HevcPicture.FromPacked(width, height, samples, numbers, row);
            }
            finally { _ = whole.Unlock(); }
        }
        finally { Marshal.ReleaseComObject(whole); }
    }

    // Memory for so many bytes, as Media Foundation passes it about.
    private static (IMFSample Sample, IMFMediaBuffer Buffer) Sample(int size)
    {
        Check(MFCreateMemoryBuffer(size, out var buffer));
        IMFSample? sample = null;
        var ready = false;
        try
        {
            Check(MFCreateSample(out sample));
            Check(sample.AddBuffer(buffer));
            ready = true;
            return (sample, buffer);
        }
        finally
        {
            if (!ready)
            {
                if (sample is not null) Marshal.ReleaseComObject(sample);
                Marshal.ReleaseComObject(buffer);
            }
        }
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
