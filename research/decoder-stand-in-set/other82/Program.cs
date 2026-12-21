// Issue #82: copies of the stand-in set's originals in other colour profiles and in the other formats the scan takes in,
// each the same capture as its original.
//
//   Make <set> <icc folder> <out>
//
// <icc folder> holds the profiles converted into: AdobeRGB1998.icc and "ROMM RGB.icc" (ProPhoto RGB) from macOS's
// /System/Library/ColorSync/Profiles, sRGB-v4.icc (Compact-ICC-Profiles, CC0: an ICC v4 matrix sRGB), and
// sRGB_v4_ICC_preference.icc (the ICC's own v4 sRGB, built on tables: mAB/mBA, Lab PCS), and "sRGB Profile.icc" (macOS).
// Every conversion is relative colorimetric with no black point compensation, from the picture's own profile.
//
// <out>/profiles: each source whole, as a JPEG at quality 92 with its EXIF kept, in Adobe RGB, ProPhoto RGB, ICC v4 sRGB
//   and the table-based sRGB (relative colorimetric, as asked, and perceptual: every decoder reads such a file by its
//   perceptual table, the profile's own intent); and in Adobe RGB marked by EXIF alone (colour space uncalibrated, interoperability index
//   R03, no ICC profile), as a camera writes it. Two sources also as TIFF at half size: Adobe RGB at 8 bits, ProPhoto RGB
//   at 16 bits, each carrying its profile. A TIFF is given an EXIF directory with the capture time, as an export carries,
//   which Magick.NET's TIFF writer leaves out.
// <out>/formats: a few sources at half size as GIF (sRGB, 256 colours, Floyd-Steinberg, no profile), BMP (sRGB, 24-bit
//   BITMAPINFOHEADER, no profile), TIFF at 8 bits (sRGB, its profile) and 16 bits (the original's Display P3), WebP lossy
//   (quality 85, sRGB, no profile, as a web export) and lossless (Display P3 kept); EXIF kept where the format holds it.
using System.Buffers.Binary;
using System.Text;
using ImageMagick;

var (set, icc, output) = (args[0], args[1], args[2]);
ColorProfile Icc(string name) => new(Path.Combine(icc, name));
var adobe = Icc("AdobeRGB1998.icc");
var prophoto = Icc("ROMM RGB.icc");
var srgbV4 = Icc("sRGB-v4.icc");
var lut = Icc("sRGB_v4_ICC_preference.icc");
var srgb = Icc("sRGB Profile.icc");

string[] profileSources = ["IMG_3043.HEIC", "IMG_3044.HEIC", "IMG_3049.HEIC", "IMG_3137.HEIC", "IMG_3080.JPG"];
string[] tiffSources = ["IMG_3044.HEIC", "IMG_3080.JPG"];
string[] formatSources = ["IMG_3043.HEIC", "IMG_3044.HEIC", "IMG_3137.HEIC", "IMG_3080.JPG"];
var profiles = Directory.CreateDirectory(Path.Combine(output, "profiles")).FullName;
var formats = Directory.CreateDirectory(Path.Combine(output, "formats")).FullName;

MagickImage Load(string name, bool half)
{
    var image = new MagickImage(Path.Combine(set, "originals", name));
    image.AutoOrient();
    if (half) image.Resize(new Percentage(50));
    image.RenderingIntent = RenderingIntent.Relative;
    image.BlackPointCompensation = false;
    return image;
}

MagickImage Into(MagickImage source, ColorProfile target)
{
    var copy = (MagickImage)source.Clone();
    copy.TransformColorSpace(target);
    return copy;
}

void Jpeg(MagickImage image, string path) { image.Quality = 92; image.Write(path, MagickFormat.Jpeg); }

void Tiff(MagickImage image, string path, uint depth)
{
    var exif = image.GetExifProfile();
    image.Depth = depth;
    image.Settings.Compression = CompressionMethod.Zip;
    image.Write(path, MagickFormat.Tiff);
    File.WriteAllBytes(path, Exif.IntoTiff(File.ReadAllBytes(path), exif));
}

foreach (var name in profileSources)
{
    var id = Path.GetFileNameWithoutExtension(name);
    using var whole = Load(name, half: false);
    using (var a = Into(whole, adobe)) Jpeg(a, Path.Combine(profiles, $"{id}.adobe.jpg"));
    using (var p = Into(whole, prophoto)) Jpeg(p, Path.Combine(profiles, $"{id}.prophoto.jpg"));
    using (var s = Into(whole, srgbV4)) Jpeg(s, Path.Combine(profiles, $"{id}.srgb-v4.jpg"));
    using (var l = Into(whole, lut)) Jpeg(l, Path.Combine(profiles, $"{id}.lut.jpg"));
    using (var source = (MagickImage)whole.Clone())
    {
        source.RenderingIntent = RenderingIntent.Perceptual;
        using var l = Into(source, lut);
        Jpeg(l, Path.Combine(profiles, $"{id}.lut-perceptual.jpg"));
    }
    using (var e = Into(whole, adobe))
    {
        var exif = whole.GetExifProfile();
        e.RemoveProfile("icc");
        e.RemoveProfile("exif");
        e.RemoveProfile("xmp");
        var path = Path.Combine(profiles, $"{id}.adobe-exif.jpg");
        Jpeg(e, path);
        File.WriteAllBytes(path, Exif.Into(File.ReadAllBytes(path), Exif.AdobeByExif(exif)));
    }
    if (tiffSources.Contains(name))
    {
        using var half = Load(name, half: true);
        using (var a = Into(half, adobe)) Tiff(a, Path.Combine(profiles, $"{id}.adobe-8.tif"), 8);
        using (var p = Into(half, prophoto)) Tiff(p, Path.Combine(profiles, $"{id}.prophoto-16.tif"), 16);
    }
    Console.WriteLine($"profiles {id}");
}

foreach (var name in formatSources)
{
    var id = Path.GetFileNameWithoutExtension(name);
    using var half = Load(name, half: true);
    using (var g = Into(half, srgb))
    {
        g.RemoveProfile("icc");
        g.Quantize(new QuantizeSettings { Colors = 256, DitherMethod = DitherMethod.FloydSteinberg });
        g.Write(Path.Combine(formats, $"{id}.gif"), MagickFormat.Gif);
    }
    using (var b = Into(half, srgb))
    {
        b.RemoveProfile("icc"); b.RemoveProfile("exif"); b.RemoveProfile("xmp");
        b.Depth = 8;
        b.Write(Path.Combine(formats, $"{id}.bmp"), MagickFormat.Bmp3);
    }
    using (var t = Into(half, srgb)) Tiff(t, Path.Combine(formats, $"{id}.srgb-8.tif"), 8);
    using (var t = (MagickImage)half.Clone()) Tiff(t, Path.Combine(formats, $"{id}.p3-16.tif"), 16);
    using (var w = Into(half, srgb))
    {
        w.RemoveProfile("icc");
        w.Quality = 85;
        w.Write(Path.Combine(formats, $"{id}.lossy.webp"), MagickFormat.WebP);
    }
    using (var w = (MagickImage)half.Clone())
    {
        w.Settings.SetDefine(MagickFormat.WebP, "lossless", true);
        w.Write(Path.Combine(formats, $"{id}.lossless.webp"), MagickFormat.WebP);
    }
    Console.WriteLine($"formats {id}");
}

// The EXIF a camera writes for an Adobe RGB JPEG with no ICC profile: colour space uncalibrated (0xFFFF) and the
// interoperability index R03, which Magick.NET cannot write, so it is built here and put first in the JPEG.
static class Exif
{
    public static byte[] AdobeByExif(IExifProfile? source)
    {
        string? Text(ExifTag<string> tag) => source?.GetValue(tag)?.Value?.Trim('\0', ' ');
        var ifd0 = new List<(ushort Tag, ushort Type, byte[] Value)>();
        void Ascii(List<(ushort, ushort, byte[])> to, ushort tag, string? s) { if (!string.IsNullOrEmpty(s)) to.Add((tag, 2, Encoding.ASCII.GetBytes(s + "\0"))); }
        Ascii(ifd0, 0x010F, Text(ExifTag.Make));
        Ascii(ifd0, 0x0110, Text(ExifTag.Model));
        ifd0.Add((0x0112, 3, [1, 0]));
        ifd0.Add((0x8769, 4, new byte[4])); // the Exif IFD, filled in below
        var exif = new List<(ushort Tag, ushort Type, byte[] Value)> { (0x9000, 7, "0232"u8.ToArray()) };
        Ascii(exif, 0x9003, Text(ExifTag.DateTimeOriginal));
        Ascii(exif, 0x9011, Text(ExifTag.OffsetTimeOriginal));
        Ascii(exif, 0x9291, Text(ExifTag.SubsecTimeOriginal));
        exif.Add((0xA001, 3, [0xFF, 0xFF]));
        exif.Add((0xA005, 4, new byte[4])); // the interoperability IFD
        var interop = new List<(ushort Tag, ushort Type, byte[] Value)> { (0x0001, 2, "R03\0"u8.ToArray()), (0x0002, 7, "0100"u8.ToArray()) };

        // Little-endian TIFF: header, IFD0, the Exif IFD, the interoperability IFD, each followed by its long values.
        static int Size(List<(ushort, ushort, byte[] V)> ifd) => 2 + ifd.Count * 12 + 4 + ifd.Sum(e => e.V.Length > 4 ? e.V.Length + (e.V.Length & 1) : 0);
        int at0 = 8, atExif = at0 + Size(ifd0), atInterop = atExif + Size(exif);
        BinaryPrimitives.WriteInt32LittleEndian(ifd0[^1].Value, atExif);
        BinaryPrimitives.WriteInt32LittleEndian(exif[^1].Value, atInterop);
        var tiff = new byte[atInterop + Size(interop)];
        "II*\0"u8.CopyTo(tiff); BinaryPrimitives.WriteInt32LittleEndian(tiff.AsSpan(4), at0);
        void Write(List<(ushort Tag, ushort Type, byte[] V)> ifd, int at)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(at), (ushort)ifd.Count);
            var extra = at + 2 + ifd.Count * 12 + 4;
            for (var i = 0; i < ifd.Count; i++)
            {
                var (tag, type, v) = ifd[i];
                var e = at + 2 + i * 12;
                BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(e), tag);
                BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(e + 2), type);
                BinaryPrimitives.WriteInt32LittleEndian(tiff.AsSpan(e + 4), type == 3 ? v.Length / 2 : type == 4 ? v.Length / 4 : v.Length);
                if (v.Length <= 4) v.CopyTo(tiff, e + 8);
                else { BinaryPrimitives.WriteInt32LittleEndian(tiff.AsSpan(e + 8), extra); v.CopyTo(tiff, extra); extra += v.Length + (v.Length & 1); }
            }
        }
        Write(ifd0, at0); Write(exif, atExif); Write(interop, atInterop);
        return [.. "Exif\0\0"u8.ToArray(), .. tiff];
    }

    // A little-endian TIFF from Magick.NET given an EXIF directory with the capture time and colour space: IFD0 copied to
    // the end with the directory's pointer added (its long values stay where they are), the directory after it.
    public static byte[] IntoTiff(byte[] tiff, IExifProfile? source)
    {
        if (tiff[0] != (byte)'I' || source is null) return tiff;
        string? Text(ExifTag<string> tag) => source.GetValue(tag)?.Value?.Trim('\0', ' ');
        var at = BinaryPrimitives.ReadInt32LittleEndian(tiff.AsSpan(4));
        var n = BinaryPrimitives.ReadUInt16LittleEndian(tiff.AsSpan(at));
        var entries = Enumerable.Range(0, n).Select(i => tiff.AsSpan(at + 2 + i * 12, 12).ToArray()).Where(e => BinaryPrimitives.ReadUInt16LittleEndian(e) != 0x8769).ToList();
        var next = BinaryPrimitives.ReadInt32LittleEndian(tiff.AsSpan(at + 2 + n * 12));
        var exif = new List<(ushort Tag, ushort Type, byte[] V)> { (0x9000, 7, "0232"u8.ToArray()) };
        void Ascii(ushort tag, string? s) { if (!string.IsNullOrEmpty(s)) exif.Add((tag, 2, Encoding.ASCII.GetBytes(s + "\0"))); }
        Ascii(0x9003, Text(ExifTag.DateTimeOriginal));
        Ascii(0x9011, Text(ExifTag.OffsetTimeOriginal));
        Ascii(0x9291, Text(ExifTag.SubsecTimeOriginal));
        exif.Add((0xA001, 3, [0xFF, 0xFF]));
        var start = tiff.Length + (tiff.Length & 1);
        var ifd0 = start;
        var exifAt = ifd0 + 2 + (entries.Count + 1) * 12 + 4;
        var pointer = new byte[12];
        BinaryPrimitives.WriteUInt16LittleEndian(pointer, 0x8769); BinaryPrimitives.WriteUInt16LittleEndian(pointer.AsSpan(2), 4);
        BinaryPrimitives.WriteInt32LittleEndian(pointer.AsSpan(4), 1); BinaryPrimitives.WriteInt32LittleEndian(pointer.AsSpan(8), exifAt);
        entries.Add(pointer);
        entries.Sort((a, b) => BinaryPrimitives.ReadUInt16LittleEndian(a).CompareTo(BinaryPrimitives.ReadUInt16LittleEndian(b)));
        var o = new List<byte>(tiff);
        if ((tiff.Length & 1) == 1) o.Add(0);
        o.AddRange(BitConverter.GetBytes((ushort)entries.Count));
        foreach (var e in entries) o.AddRange(e);
        o.AddRange(BitConverter.GetBytes(next));
        var extra = exifAt + 2 + exif.Count * 12 + 4;
        var tail = new List<byte>();
        o.AddRange(BitConverter.GetBytes((ushort)exif.Count));
        foreach (var (tag, type, v) in exif)
        {
            o.AddRange(BitConverter.GetBytes(tag)); o.AddRange(BitConverter.GetBytes(type));
            o.AddRange(BitConverter.GetBytes(type == 3 ? v.Length / 2 : v.Length));
            if (v.Length <= 4) { o.AddRange(v); o.AddRange(new byte[4 - v.Length]); }
            else { o.AddRange(BitConverter.GetBytes(extra + tail.Count)); tail.AddRange(v); if ((v.Length & 1) == 1) tail.Add(0); }
        }
        o.AddRange(BitConverter.GetBytes(0));
        o.AddRange(tail);
        var result = o.ToArray();
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(4), ifd0);
        return result;
    }

    // The JPEG with its JFIF segment taken out and this APP1 put straight after the start of image, as a camera writes it.
    public static byte[] Into(byte[] jpeg, byte[] app1)
    {
        var o = new List<byte> { 0xFF, 0xD8, 0xFF, 0xE1, (byte)((app1.Length + 2) >> 8), (byte)(app1.Length + 2) };
        o.AddRange(app1);
        var p = 2;
        while (jpeg[p] == 0xFF && jpeg[p + 1] != 0xDA)
        {
            var n = BinaryPrimitives.ReadUInt16BigEndian(jpeg.AsSpan(p + 2));
            if (!(jpeg[p + 1] == 0xE0 || jpeg[p + 1] == 0xE1 || jpeg[p + 1] == 0xE2)) o.AddRange(jpeg.AsSpan(p, n + 2).ToArray());
            p += n + 2;
        }
        o.AddRange(jpeg.AsSpan(p).ToArray());
        return [.. o];
    }
}
