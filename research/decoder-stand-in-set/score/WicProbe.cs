// Issue #63: why WIC turns a Display P3 photo into sRGB unlike every other decoder. WIC's pipeline as WicPictureDecoder runs
// it, with its colour step swapped:
//   wic16    as the branch does it: WIC's colour transform at sixteen bits a channel (should equal "wic")
//   wic8     WIC's colour transform at eight bits a channel
//   wicraw   no colour transform: the picture's own values, as if they were sRGB
//   wicown   no WIC transform; Trovolve turns a matrix/TRC ICC profile into sRGB itself (relative colorimetric, clipped);
//            any other profile, or an EXIF colour space, through WIC's transform (ADR 0003's route on Windows, issue #82)
//   wicownc  wicown, with WIC's HEIC bias (0.8, 0.25, 1.1) added before the conversion, as issue #54 decided
//   wicownr  wicown, with a HEIC's pixels first rebuilt as libheif makes them (Rebuild.cs, issue #67)
// Each picture's profile, and how much of it lies outside sRGB, goes into its record as "profile".
#if WINDOWS
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace StandInProbe;

sealed class WicProbe(string mode) : IPictureDecoder
{
    static readonly Guid FactoryClass = new("317d06e8-5f24-433d-bdf7-79ce68d8abc2");
    static readonly Guid Bgr24 = new("6fddc324-4e03-4bfe-b185-3d77768dc90c");
    static readonly Guid Rgba64 = new("6fddc324-4e03-4bfe-b185-3d77768dc916");
    const int ExifColorSpace = 2, Srgb = 1, AdobeRgb = 2;
    static readonly double[] Bias = [0.8, 0.25, 1.1];
    [ThreadStatic] public static string? LastNote;

    // Apple's Display P3 profile, taken from the picture STANDIN_P3 names (issue #70: the nclx twins carry none).
    static readonly Lazy<byte[]?> DisplayP3 = new(() =>
        Environment.GetEnvironmentVariable("STANDIN_P3") is { Length: > 0 } path ? IccOf(File.ReadAllBytes(path)) : null);

    // XYZ (D50) to linear sRGB, Bradford-adapted, as ICC profiles are D50.
    static readonly double[,] XyzD50ToSrgb = { { 3.1338561, -1.6168667, -0.4906146 }, { -0.9787684, 1.9161415, 0.0334540 }, { 0.0719453, -0.2289914, 1.4052427 } };

    public Task<DecodedPicture> DecodeAsync(byte[] bytes, PictureFormat format, CancellationToken ct) => Task.FromResult(Decode(bytes, format));

    DecodedPicture Decode(byte[] bytes, PictureFormat format)
    {
        // Issue #69: a HEIC through Media Foundation's HEVC decoder, made into RGB as libheif does, then its ICC profile
        // turned into sRGB by Trovolve; anything else as "wicown".
        if (mode == "mfown" && format == PictureFormat.Heic)
        {
            LastNote = null;
            var heif = HeifFile.Read(bytes);
            var (rgb8, w, h) = MfHevc.Rgb(MfHevc.Decode(heif, out _), heif);
            // Issue #70: an nclx HEIC with Display P3 primaries rendered as Display P3 with the sRGB curve (ADR 0002), whatever
            // transfer it names; any other nclx as it is.
            var icc = IccOf(bytes) ?? (Heif.PrimaryColour(bytes).StartsWith("nclx 12/", StringComparison.Ordinal) ? DisplayP3.Value : null);
            if (icc is { } profile && Matrix.From(profile) is { } matrix)
            {
                var deep = new ushort[w * h * 4];
                for (var p = 0; p < w * h; p++) for (var k = 0; k < 3; k++) deep[p * 4 + k] = (ushort)(rgb8[p * 3 + k] * 257);
                var (converted, outside) = matrix.ToSrgb(deep, w, h, null);
                LastNote = $"Media Foundation; {matrix.Describe()}; outside sRGB {outside:P2}";
                rgb8 = converted;
            }
            return new DecodedPicture(w, h, rgb8);
        }
        LastNote = null;
        var made = new List<object>();
        T Keep<T>(T o) where T : class { made.Add(o); return o; }
        var pinned = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        try
        {
            var factory = Keep((IWICImagingFactory)Activator.CreateInstance(Type.GetTypeFromCLSID(FactoryClass, true)!)!);
            Check(factory.CreateStream(out var stream)); Keep(stream);
            Check(stream.InitializeFromMemory(pinned.AddrOfPinnedObject(), bytes.Length));
            Check(factory.CreateDecoderFromStream(stream, IntPtr.Zero, 0, out var decoder)); Keep(decoder);
            Check(decoder.GetFrame(0, out var frame)); Keep(frame);
            Check(frame.GetSize(out var width, out var height));
            var orientation = Orientation(frame, Keep);

            IWICBitmapSource Converted(IWICBitmapSource from, Guid f)
            {
                Check(factory.CreateFormatConverter(out var c)); Keep(c);
                var g = f;
                Check(c.Initialize(from, ref g, 0, IntPtr.Zero, 0, 0));
                return (IWICBitmapSource)c;
            }

            var (carried, standard, icc) = Profile(factory, frame, Keep);
            byte[] rgb;
            if (mode is "wicown" or "wicownc" or "wicownr" or "mfown" && icc is not null && Matrix.From(icc) is { } m)
            {
                var raw = new ushort[width * height * 4];
                if (mode == "wicownr" && format == PictureFormat.Heic)
                {
                    // Issue #67: the HEIC's pixels rebuilt as libheif makes them, before the colour is converted.
                    var (stored, _, _) = Stored(bytes);
                    var rebuilt = Rebuild.Picture(stored, width, height, Rebuild.Phase(bytes));
                    for (var p = 0; p < width * height; p++)
                        for (var k = 0; k < 3; k++) raw[p * 4 + k] = (ushort)(rebuilt[p * 3 + k] * 257);
                }
                else
                {
                    var deep = Converted((IWICBitmapSource)frame, Rgba64);
                    var h = GCHandle.Alloc(raw, GCHandleType.Pinned);
                    try { Check(deep.CopyPixels(IntPtr.Zero, width * 8, raw.Length * 2, h.AddrOfPinnedObject())); } finally { h.Free(); }
                }
                var bias = mode == "wicownc" && format == PictureFormat.Heic;
                var (pixels, outside) = m.ToSrgb(raw, width, height, bias ? Bias : null);
                LastNote = $"{m.Describe()}; outside sRGB {outside:P2}";
                rgb = pixels;
            }
            else
            {
                var source = (IWICBitmapSource)frame;
                if (mode != "wicraw" && carried is not null)
                {
                    // Issue #82: where Trovolve's own conversion does not apply, WIC's transform is the fallback.
                    LastNote = icc is null ? "WIC's transform, from the EXIF colour space" : "WIC's transform, the profile not a matrix one";
                    var deep = mode != "wic8";
                    var f = deep ? Rgba64 : Bgr24;
                    source = Converted(source, f);
                    Check(factory.CreateColorTransformer(out var t)); Keep(t);
                    if (t.Initialize(source, carried, standard!, ref f) >= 0) source = (IWICBitmapSource)t;
                }
                source = Converted(source, Bgr24);
                var bgr = new byte[width * height * 3];
                var h = GCHandle.Alloc(bgr, GCHandleType.Pinned);
                try { Check(source.CopyPixels(IntPtr.Zero, width * 3, bgr.Length, h.AddrOfPinnedObject())); } finally { h.Free(); }
                for (var i = 0; i < bgr.Length; i += 3) (bgr[i], bgr[i + 2]) = (bgr[i + 2], bgr[i]);
                rgb = bgr;
            }
            return Rotate(rgb, width, height, orientation);
        }
        finally
        {
            pinned.Free();
            for (var i = made.Count - 1; i >= 0; i--) Marshal.ReleaseComObject(made[i]);
        }
    }

    // 8-bit RGB in a matrix ICC profile's colours turned into sRGB by Trovolve; null when the profile is not a matrix one.
    public static byte[]? ToSrgb(byte[] rgb, int w, int h, byte[] icc)
    {
        if (Matrix.From(icc) is not { } m) return null;
        var deep = new ushort[w * h * 4];
        for (var p = 0; p < w * h; p++) for (var k = 0; k < 3; k++) deep[p * 4 + k] = (ushort)(rgb[p * 3 + k] * 257);
        return m.ToSrgb(deep, w, h, null).Rgb;
    }

    // The picture as WIC decodes it, as stored: not turned, no colour transform, eight bits a channel (issue #67).
    public static (byte[] Rgb, int Width, int Height) Stored(byte[] bytes)
    {
        var made = new List<object>();
        T Keep<T>(T o) where T : class { made.Add(o); return o; }
        var pinned = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        try
        {
            var factory = Keep((IWICImagingFactory)Activator.CreateInstance(Type.GetTypeFromCLSID(FactoryClass, true)!)!);
            Check(factory.CreateStream(out var stream)); Keep(stream);
            Check(stream.InitializeFromMemory(pinned.AddrOfPinnedObject(), bytes.Length));
            Check(factory.CreateDecoderFromStream(stream, IntPtr.Zero, 0, out var decoder)); Keep(decoder);
            Check(decoder.GetFrame(0, out var frame)); Keep(frame);
            Check(frame.GetSize(out var width, out var height));
            Check(factory.CreateFormatConverter(out var c)); Keep(c);
            var f = Bgr24;
            Check(c.Initialize((IWICBitmapSource)frame, ref f, 0, IntPtr.Zero, 0, 0));
            var bgr = new byte[width * height * 3];
            var h = GCHandle.Alloc(bgr, GCHandleType.Pinned);
            try { Check(((IWICBitmapSource)c).CopyPixels(IntPtr.Zero, width * 3, bgr.Length, h.AddrOfPinnedObject())); } finally { h.Free(); }
            for (var i = 0; i < bgr.Length; i += 3) (bgr[i], bgr[i + 2]) = (bgr[i + 2], bgr[i]);
            return (bgr, width, height);
        }
        finally { pinned.Free(); for (var i = made.Count - 1; i >= 0; i--) Marshal.ReleaseComObject(made[i]); }
    }

    // The picture's embedded ICC profile, as WIC reads it; null when it has none.
    public static byte[]? IccOf(byte[] bytes)
    {
        var made = new List<object>();
        T Keep<T>(T o) where T : class { made.Add(o); return o; }
        var pinned = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        try
        {
            var factory = Keep((IWICImagingFactory)Activator.CreateInstance(Type.GetTypeFromCLSID(FactoryClass, true)!)!);
            Check(factory.CreateStream(out var stream)); Keep(stream);
            Check(stream.InitializeFromMemory(pinned.AddrOfPinnedObject(), bytes.Length));
            Check(factory.CreateDecoderFromStream(stream, IntPtr.Zero, 0, out var decoder)); Keep(decoder);
            Check(decoder.GetFrame(0, out var frame)); Keep(frame);
            return Profile(factory, frame, Keep).Icc;
        }
        finally { pinned.Free(); for (var i = made.Count - 1; i >= 0; i--) Marshal.ReleaseComObject(made[i]); }
    }

    static void Check(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }

    static int Orientation(IWICBitmapFrameDecode frame, Func<IWICMetadataQueryReader, IWICMetadataQueryReader> keep)
    {
        if (frame.GetMetadataQueryReader(out var reader) < 0) return 1;
        keep(reader);
        var value = new PropVariant();
        try { return reader.GetMetadataByName("System.Photo.Orientation", ref value) >= 0 && value.Type == 18 && value.Number is >= 1 and <= 8 ? value.Number : 1; }
        finally { PropVariantClear(ref value); }
    }

    // The picture's profile, as WicPictureDecoder picks it, with its bytes when it is an ICC profile.
    static (IWICColorContext? Carried, IWICColorContext? Standard, byte[]? Icc) Profile(IWICImagingFactory factory, IWICBitmapFrameDecode frame, Func<object, object> keep)
    {
        if (frame.GetColorContexts(0, null, out var count) < 0 || count == 0) return (null, null, null);
        var contexts = new IWICColorContext[count];
        for (var i = 0; i < count; i++) { factory.CreateColorContext(out var c); contexts[i] = (IWICColorContext)keep(c); }
        if (frame.GetColorContexts(count, contexts, out _) < 0) return (null, null, null);
        var carried = contexts.FirstOrDefault(c => c.GetContextType(out var type) >= 0 && type != ExifColorSpace) ?? contexts[0];
        if (carried.GetContextType(out var kind) >= 0 && kind == ExifColorSpace && (carried.GetExifColorSpace(out var space) < 0 || space != AdobeRgb)) return (null, null, null);
        byte[]? icc = null;
        if (kind != ExifColorSpace && carried.GetProfileBytes(0, IntPtr.Zero, out var size) >= 0 && size > 0)
        {
            icc = new byte[size];
            var h = GCHandle.Alloc(icc, GCHandleType.Pinned);
            try { Check(carried.GetProfileBytes(size, h.AddrOfPinnedObject(), out _)); } finally { h.Free(); }
        }
        factory.CreateColorContext(out var standard); keep(standard);
        Check(standard.InitializeFromExifColorSpace(Srgb));
        return (carried, standard, icc);
    }

    // Turned the right way up, as EXIF numbers the orientations.
    static DecodedPicture Rotate(byte[] rgb, int w, int h, int o)
    {
        if (o == 1) return new DecodedPicture(w, h, rgb);
        var (across, down) = o >= 5 ? (h, w) : (w, h);
        var output = new byte[rgb.Length];
        for (var y = 0; y < down; y++)
            for (var x = 0; x < across; x++)
            {
                var (sx, sy) = o switch
                {
                    2 => (w - 1 - x, y), 3 => (w - 1 - x, h - 1 - y), 4 => (x, h - 1 - y),
                    5 => (y, x), 6 => (y, h - 1 - x), 7 => (w - 1 - y, h - 1 - x), _ => (w - 1 - y, x),
                };
                Buffer.BlockCopy(rgb, (sy * w + sx) * 3, output, (y * across + x) * 3, 3);
            }
        return new DecodedPicture(across, down, output);
    }

    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVariant value);

    // A matrix/TRC ICC profile: three tone curves and the primaries in XYZ (D50). Null for a profile built on tables.
    sealed class Matrix
    {
        readonly Func<double, double>[] curves = new Func<double, double>[3];
        readonly double[,] toSrgb = new double[3, 3];
        string text = "";

        public string Describe() => text;

        public static Matrix? From(byte[] icc)
        {
            var tags = new Dictionary<string, (int At, int Size)>();
            var n = BinaryPrimitives.ReadInt32BigEndian(icc.AsSpan(128));
            for (var i = 0; i < n; i++)
            {
                var e = 132 + i * 12;
                tags[System.Text.Encoding.ASCII.GetString(icc, e, 4)] = (BinaryPrimitives.ReadInt32BigEndian(icc.AsSpan(e + 4)), BinaryPrimitives.ReadInt32BigEndian(icc.AsSpan(e + 8)));
            }
            if (!new[] { "rXYZ", "gXYZ", "bXYZ", "rTRC", "gTRC", "bTRC" }.All(tags.ContainsKey)) return null;
            var m = new Matrix();
            double S15(int at) => BinaryPrimitives.ReadInt32BigEndian(icc.AsSpan(at)) / 65536.0;
            var rgbToXyz = new double[3, 3];
            string[] xyz = ["rXYZ", "gXYZ", "bXYZ"], trc = ["rTRC", "gTRC", "bTRC"];
            for (var c = 0; c < 3; c++)
            {
                var at = tags[xyz[c]].At + 8;
                for (var r = 0; r < 3; r++) rgbToXyz[r, c] = S15(at + r * 4);
                m.curves[c] = Curve(icc, tags[trc[c]].At, out var said);
                if (c == 0) m.text = said;
            }
            for (var r = 0; r < 3; r++)
                for (var c = 0; c < 3; c++)
                    m.toSrgb[r, c] = XyzD50ToSrgb[r, 0] * rgbToXyz[0, c] + XyzD50ToSrgb[r, 1] * rgbToXyz[1, c] + XyzD50ToSrgb[r, 2] * rgbToXyz[2, c];
            var version = $"v{icc[8]}.{icc[9] >> 4}";
            m.text = $"{version}, intent {BinaryPrimitives.ReadInt32BigEndian(icc.AsSpan(64))}, {(tags.ContainsKey("A2B0") ? "with A2B0, " : "")}{m.text}, " +
                     $"to sRGB [{string.Join(" ", Enumerable.Range(0, 9).Select(i => m.toSrgb[i / 3, i % 3].ToString("0.000")))}]";
            return m;
        }

        static Func<double, double> Curve(byte[] icc, int at, out string said)
        {
            var type = System.Text.Encoding.ASCII.GetString(icc, at, 4);
            if (type == "curv")
            {
                var count = BinaryPrimitives.ReadInt32BigEndian(icc.AsSpan(at + 8));
                if (count == 0) { said = "curv identity"; return v => v; }
                if (count == 1) { var g = BinaryPrimitives.ReadUInt16BigEndian(icc.AsSpan(at + 12)) / 256.0; said = $"curv gamma {g:0.000}"; return v => Math.Pow(v, g); }
                var table = Enumerable.Range(0, count).Select(i => BinaryPrimitives.ReadUInt16BigEndian(icc.AsSpan(at + 12 + i * 2)) / 65535.0).ToArray();
                said = $"curv table {count}";
                return v => { var p = v * (count - 1); var i = (int)Math.Min(Math.Floor(p), count - 2); return table[i] + (table[i + 1] - table[i]) * (p - i); };
            }
            if (type == "para")
            {
                var fn = BinaryPrimitives.ReadUInt16BigEndian(icc.AsSpan(at + 8));
                double P(int i) => BinaryPrimitives.ReadInt32BigEndian(icc.AsSpan(at + 12 + i * 4)) / 65536.0;
                var (g, a, b, c, d, e, f) = (P(0), fn >= 1 ? P(1) : 1, fn >= 1 ? P(2) : 0, fn >= 2 ? P(3) : 0, fn >= 3 ? P(4) : 0, fn == 4 ? P(5) : 0, fn == 4 ? P(6) : 0);
                said = $"para {fn} g={g:0.0000} a={a:0.0000} b={b:0.0000} c={c:0.0000} d={d:0.0000}";
                return fn switch
                {
                    0 => v => Math.Pow(v, g),
                    1 => v => v >= -b / a ? Math.Pow(a * v + b, g) : 0,
                    2 => v => v >= -b / a ? Math.Pow(a * v + b, g) + c : c,
                    3 => v => v >= d ? Math.Pow(a * v + b, g) : c * v,
                    _ => v => v >= d ? Math.Pow(a * v + b, g) + e : c * v + f,
                };
            }
            throw new NotSupportedException(type);
        }

        static double Encode(double l) => l <= 0.0031308 ? 12.92 * l : 1.055 * Math.Pow(l, 1 / 2.4) - 0.055;

        // Each pixel through the curves and the matrix, clipped to sRGB; and how many pixels lay outside it.
        public (byte[] Rgb, double Outside) ToSrgb(ushort[] rgba, int w, int h, double[]? bias)
        {
            var output = new byte[w * h * 3];
            var lut = new double[3][];
            for (var c = 0; c < 3; c++) { lut[c] = new double[65536]; for (var v = 0; v < 65536; v++) lut[c][v] = curves[c](v / 65535.0); }
            long outside = 0;
            for (var p = 0; p < w * h; p++)
            {
                var lin = new double[3];
                for (var c = 0; c < 3; c++)
                {
                    var v = (int)rgba[p * 4 + c];
                    if (bias is not null) v = Math.Clamp((int)Math.Round(v + bias[c] * 257), 0, 65535);
                    lin[c] = lut[c][v];
                }
                var out_ = false;
                for (var r = 0; r < 3; r++)
                {
                    var l = toSrgb[r, 0] * lin[0] + toSrgb[r, 1] * lin[1] + toSrgb[r, 2] * lin[2];
                    if (l < -1e-4 || l > 1 + 1e-4) out_ = true;
                    output[p * 3 + r] = (byte)Math.Clamp(Math.Round(Encode(Math.Clamp(l, 0, 1)) * 255), 0, 255);
                }
                if (out_) outside++;
            }
            return (output, (double)outside / (w * h));
        }
    }
}
#endif
