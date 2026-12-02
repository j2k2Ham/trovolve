// Issue #69: a HEIC decoded through Media Foundation's HEVC decoder (from the HEVC Video Extensions) to YCbCr, then turned
// into RGB by Trovolve as libheif does: BT.601, full range, each chroma sample repeated over its 2 x 2 block, rounded to
// nearest; then turned by the HEIF's irot and imir. Each tile of a grid is decoded on its own and put in its place.
#if WINDOWS
using System.Diagnostics;
using System.Runtime.InteropServices;
using Vortice.MediaFoundation;

namespace StandInProbe;

static class MfHevc
{
    static readonly Guid Hevc = new("43564548-0000-0010-8000-00AA00389B71");
    static readonly Guid Nv12 = new("3231564E-0000-0010-8000-00AA00389B71");
    static readonly Guid Video = new("73646976-0000-0010-8000-00AA00389B71");
    static readonly Guid MajorType = new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
    static readonly Guid Subtype = new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
    static readonly Guid FrameSize = new("1652c33d-d6b2-4012-b834-72030849a37d");
    static readonly object Started = new();
    static bool started;

    public static string Decoder = "";
    public static readonly bool Trace = Environment.GetEnvironmentVariable("STANDIN_TRACE") == "1";

    // The YCbCr planes of a HEIC, as stored (before irot and imir): luma, and chroma at half size.
    public sealed record Planes(int Width, int Height, byte[] Y, byte[] Cb, byte[] Cr);

    static IMFTransform Create()
    {
        lock (Started)
        {
            if (!started) { MediaFactory.MFStartup(); started = true; }
        }
        // A synchronous decoder only: the software one, which needs no Direct3D device.
        MediaFactory.MFTEnumEx(TransformCategoryGuids.VideoDecoder, 0x1 | 0x10 | 0x40,
            new RegisterTypeInfo { GuidMajorType = Video, GuidSubtype = Hevc }, null, out var found, out var count);
        if (count == 0) throw new InvalidOperationException("no HEVC decoder: HEVC Video Extensions are not installed");
        var activate = new IMFActivate(Marshal.ReadIntPtr(found));
        for (var i = 1; i < count; i++) Marshal.Release(Marshal.ReadIntPtr(found, i * IntPtr.Size));
        Marshal.FreeCoTaskMem(found);
        if (Trace) Console.Error.WriteLine($"{count} HEVC decoders");
        Decoder = activate.GetString(new Guid("02cb6e1b-3e5d-4be9-8a40-34f0c4ce4c9f")) ?? "?"; // MFT_FRIENDLY_NAME_Attribute
        activate.ActivateObject<IMFTransform>(typeof(IMFTransform).GUID, out var made);
        activate.Dispose();
        return made ?? throw new InvalidOperationException("the HEVC decoder did not start");
    }

    static void SetTypes(IMFTransform t, int w, int h)
    {
        using var input = MediaFactory.MFCreateMediaType();
        input.Set(MajorType, Video); input.Set(Subtype, Hevc); input.Set(FrameSize, ((ulong)w << 32) | (uint)h);
        t.SetInputType(0, input, 0);
        SetOutput(t);
    }

    static void SetOutput(IMFTransform t)
    {
        for (var i = 0; ; i++)
        {
            using var type = t.GetOutputAvailableType(0, i);
            if (type.GetGUID(Subtype) == Nv12) { t.SetOutputType(0, type, 0); return; }
        }
    }

    // One coded picture through the decoder: its NV12, with the size the decoder gave.
    static (byte[] Nv12, int Width, int Height, int Stride) One(IMFTransform t, byte[] annexB, int index)
    {
        using var sample = MediaFactory.MFCreateSample();
        using var buffer = MediaFactory.MFCreateMemoryBuffer(annexB.Length);
        buffer.Lock(out var p, out _, out _);
        Marshal.Copy(annexB, 0, p, annexB.Length);
        buffer.Unlock();
        buffer.CurrentLength = annexB.Length;
        sample.AddBuffer(buffer);
        // Each tile its own time: the decoder gives nothing for a second picture at the same time.
        sample.SampleTime = index * 10_000_000L; sample.SampleDuration = 10_000_000;
        t.ProcessMessage(TMessageType.MessageNotifyStartOfStream, 0);
        t.ProcessInput(0, sample, 0);
        if (Trace) Console.Error.WriteLine($"input {annexB.Length} bytes accepted");
        t.ProcessMessage(TMessageType.MessageCommandDrain, 0);
        // Every frame out until the decoder asks for more input, which ends the drain and lets the next tile in.
        (byte[], int, int, int)? frame = null;
        for (var tries = 0; tries < 16; tries++)
        {
            var info = t.GetOutputStreamInfo(0);
            using var outSample = MediaFactory.MFCreateSample();
            using var outBuffer = MediaFactory.MFCreateMemoryBuffer(info.Size);
            outSample.AddBuffer(outBuffer);
            var data = new OutputDataBuffer { StreamID = 0, Sample = outSample };
            var r = t.ProcessOutput(ProcessOutputFlags.None, 1, ref data, out _);
            if (Trace) Console.Error.WriteLine($"output: 0x{r.Code:X8}, stream info size {info.Size}, flags {info.Flags}");
            if (r.Code == unchecked((int)0xC00D6D72)) break; // MF_E_TRANSFORM_NEED_MORE_INPUT
            if (r.Code == unchecked((int)0xC00D6D61)) { SetOutput(t); continue; } // MF_E_TRANSFORM_STREAM_CHANGE
            r.CheckError();
            using var type = t.GetOutputCurrentType(0);
            var size = type.GetUInt64(FrameSize);
            int w = (int)(size >> 32), h = (int)(size & 0xffffffff);
            using var contiguous = outSample.ConvertToContiguousBuffer();
            contiguous.Lock(out var q, out _, out var length);
            var bytes = new byte[length];
            Marshal.Copy(q, bytes, 0, length);
            contiguous.Unlock();
            data.Events?.Dispose();
            frame ??= (bytes, w, h, length * 2 / (3 * h));
        }
        t.ProcessMessage(TMessageType.MessageCommandFlush, 0);
        return frame ?? throw new InvalidOperationException($"the decoder gave no picture for tile {index}");
    }

    public static Planes Decode(HeifFile heif, out double milliseconds)
    {
        var watch = Stopwatch.StartNew();
        using var t = Create();
        var first = heif.Tiles[0];
        SetTypes(t, first.Width, first.Height);
        t.ProcessMessage(TMessageType.MessageNotifyBeginStreaming, 0);
        int W = heif.Width, H = heif.Height, tw = first.Width, th = first.Height;
        var y = new byte[W * H]; var cb = new byte[((W + 1) / 2) * ((H + 1) / 2)]; var cr = new byte[cb.Length];
        int cw = (W + 1) / 2, ch = (H + 1) / 2;
        for (var i = 0; i < heif.Tiles.Count; i++)
        {
            var (nv12, w, h, stride) = One(t, HeifFile.AnnexB(heif.Tiles[i]), i);
            int ox = (i % heif.Columns) * tw, oy = (i / heif.Columns) * th;
            for (var r = 0; r < Math.Min(th, h) && oy + r < H; r++)
                for (var c = 0; c < Math.Min(tw, w) && ox + c < W; c++)
                    y[(oy + r) * W + ox + c] = nv12[r * stride + c];
            var uv = stride * h;
            for (var r = 0; r < Math.Min(th, h) / 2 && oy / 2 + r < ch; r++)
                for (var c = 0; c < Math.Min(tw, w) / 2 && ox / 2 + c < cw; c++)
                {
                    cb[(oy / 2 + r) * cw + ox / 2 + c] = nv12[uv + r * stride + 2 * c];
                    cr[(oy / 2 + r) * cw + ox / 2 + c] = nv12[uv + r * stride + 2 * c + 1];
                }
        }
        t.ProcessMessage(TMessageType.MessageNotifyEndOfStream, 0);
        milliseconds = watch.Elapsed.TotalMilliseconds;
        return new Planes(W, H, y, cb, cr);
    }

    // RGB as libheif makes it, turned by the HEIF's irot and imir.
    public static (byte[] Rgb, int Width, int Height) Rgb(Planes p, HeifFile heif)
    {
        int W = p.Width, H = p.Height, cw = (W + 1) / 2;
        var rgb = new byte[W * H * 3];
        for (var y = 0; y < H; y++)
            for (var x = 0; x < W; x++)
            {
                var i = y * W + x; var c = (y / 2) * cw + x / 2;
                var (r, g, b) = HeicDiff.Rgb(p.Y[i], p.Cb[c], p.Cr[c]);
                rgb[i * 3] = (byte)Math.Clamp(Math.Round(r), 0, 255);
                rgb[i * 3 + 1] = (byte)Math.Clamp(Math.Round(g), 0, 255);
                rgb[i * 3 + 2] = (byte)Math.Clamp(Math.Round(b), 0, 255);
            }
        // irot turns anticlockwise; imir 0 mirrors left to right, 1 top to bottom.
        var (o, w, h) = (rgb, W, H);
        for (var q = 0; q < heif.Quarters; q++) (o, w, h) = TurnAnticlockwise(o, w, h);
        if (heif.Mirror is { } axis) o = Mirrored(o, w, h, axis);
        return (o, w, h);
    }

    static (byte[], int, int) TurnAnticlockwise(byte[] s, int w, int h)
    {
        var o = new byte[s.Length];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
                Buffer.BlockCopy(s, (y * w + x) * 3, o, ((w - 1 - x) * h + y) * 3, 3);
        return (o, h, w);
    }

    static byte[] Mirrored(byte[] s, int w, int h, int axis)
    {
        var o = new byte[s.Length];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var (sx, sy) = axis == 0 ? (w - 1 - x, y) : (x, h - 1 - y);
                Buffer.BlockCopy(s, (sy * w + sx) * 3, o, (y * w + x) * 3, 3);
            }
        return o;
    }
}
#endif
