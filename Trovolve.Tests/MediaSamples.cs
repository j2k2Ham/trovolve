using System.Buffers.Binary;
using System.Text;
using ImageMagick;
using Trovolve.Infrastructure.Imaging;

namespace Trovolve.Tests;

/// <summary>Small hand-built media files carrying the metadata an iPhone writes, for tests that read it back.</summary>
internal static class MediaSamples
{
    /// <summary>A JPEG whose Apple maker note names the Live Photo it is half of.</summary>
    public static byte[] Picture(string? livePhotoId = null)
    {
        using var image = new MagickImage(MagickColors.SteelBlue, 64, 48);
        var exif = new ExifProfile();
        exif.SetValue(ExifTag.DateTimeOriginal, "2024:04:07 17:35:59");
        if (livePhotoId is not null) exif.SetValue(ExifTag.MakerNote, AppleMakerNote((0x0011, 2, Encoding.ASCII.GetBytes(livePhotoId + "\0"))));
        image.SetProfile(exif);
        image.Format = MagickFormat.Jpeg;
        return image.ToByteArray();
    }

    /// <summary>A JPEG far larger than a preview, with fine detail all over, so that each way of reducing it gives bytes of its own.</summary>
    public static byte[] Large()
    {
        const int across = 1500, down = 1000;
        var rgb = new byte[across * down * 3];
        for (var i = 0; i < rgb.Length; i++) rgb[i] = (byte)(i / 3 % across * (i % 3 + 1) / 7 ^ i / (across * 3));
        return JpegWriter.Write(rgb, across, down, quality: 90);
    }

    /// <summary>
    /// A picture as an iPhone on iOS 27 saves one, its capture named by an identifier and a moment, and Apple's record of whether it was edited.
    /// The same picture at another <paramref name="quality"/> is the JPEG made from it.
    /// </summary>
    public static byte[] Capture(string identifier, byte[] record, uint quality = 90)
    {
        using var image = new MagickImage("rose:"); // a small photo Magick.NET has built in
        image.Resize(280, 184);                    // large enough that what quality costs is lost in the measures
        var exif = new ExifProfile();
        exif.SetValue(ExifTag.Make, "Apple");
        exif.SetValue(ExifTag.Orientation, (ushort)1);
        exif.SetValue(ExifTag.DateTimeOriginal, "2024:04:07 17:35:59");
        exif.SetValue(ExifTag.SubsecTimeOriginal, "648");
        exif.SetValue(ExifTag.PixelXDimension, new Number(image.Width));
        exif.SetValue(ExifTag.PixelYDimension, new Number(image.Height));
        exif.SetValue(ExifTag.MakerNote, AppleMakerNote((0x002B, 2, Encoding.ASCII.GetBytes(identifier + "\0")), (0x0054, 7, record)));
        image.SetProfile(exif);
        image.Format = MagickFormat.Jpeg;
        image.Quality = quality;
        return image.ToByteArray();
    }

    // "Apple iOS", a version, the byte order, then one directory entry for each tag: its type (2 for text, 7 for bytes) and
    // where its content is, counted from the start of the note. Content of four bytes or fewer would have to be in the entry itself.
    private static byte[] AppleMakerNote(params (ushort Tag, ushort Type, byte[] Content)[] entries)
    {
        using var note = new MemoryStream();
        note.Write("Apple iOS\0"u8);
        note.Write([0x00, 0x01, (byte)'M', (byte)'M']);
        note.Write(U16((ushort)entries.Length));
        var at = 14 + 2 + 12 * entries.Length + 4;
        foreach (var (tag, type, content) in entries)
        {
            note.Write(U16(tag)); note.Write(U16(type));
            note.Write(U32((uint)content.Length));
            note.Write(U32((uint)at));
            at += content.Length;
        }
        note.Write(U32(0));                              // no further directory
        foreach (var (_, _, content) in entries) note.Write(content);
        return note.ToArray();
    }

    /// <summary>A QuickTime movie with no picture data: header, one video track, and the phone's metadata.</summary>
    public static byte[] Movie(string? livePhotoId = null, string? creationDate = "2023-05-29T11:04:45-0400", string? position = "+35.2886-075.5161+003.214/",
        string? model = "iPhone 12 Pro Max", uint width = 1920, uint height = 1080, bool sideways = false, uint seconds = 84, DateTime? writtenUtc = null)
    {
        const uint timescale = 600;
        var epoch = new DateTime(1904, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var written = writtenUtc is { } w ? (uint)(w - epoch).TotalSeconds : 0u;

        // Unrotated, or turned a quarter: [0 1 0; -1 0 0; 0 0 1] in 16.16 and 2.30 fixed point.
        byte[] matrix = sideways
            ? [.. U32(0), .. U32(0x00010000), .. U32(0), .. U32(0xFFFF0000), .. U32(0), .. U32(0), .. U32(0), .. U32(0), .. U32(0x40000000)]
            : [.. U32(0x00010000), .. U32(0), .. U32(0), .. U32(0), .. U32(0x00010000), .. U32(0), .. U32(0), .. U32(0), .. U32(0x40000000)];

        var mvhd = Atom("mvhd", [.. U32(0), .. U32(written), .. U32(written), .. U32(timescale), .. U32(seconds * timescale), .. U32(0x00010000), .. U16(0x0100),
            .. new byte[10], .. matrix, .. new byte[24], .. U32(2)]);
        var tkhd = Atom("tkhd", [.. U32(1), .. U32(written), .. U32(written), .. U32(1), .. U32(0), .. U32(seconds * timescale), .. new byte[8],
            .. U16(0), .. U16(0), .. U16(0), .. U16(0), .. matrix, .. U32(width << 16), .. U32(height << 16)]);

        var entries = new List<(string Key, string Value)>();
        if (creationDate is not null) entries.Add(("com.apple.quicktime.creationdate", creationDate));
        if (position is not null) entries.Add(("com.apple.quicktime.location.ISO6709", position));
        if (model is not null) entries.Add(("com.apple.quicktime.model", model));
        if (livePhotoId is not null) entries.Add(("com.apple.quicktime.content.identifier", livePhotoId));

        var hdlr = Atom("hdlr", [.. U32(0), .. U32(0), .. "mdta"u8, .. new byte[12], 0]);
        var keys = Atom("keys", [.. U32(0), .. U32((uint)entries.Count),
            .. entries.SelectMany(e => (byte[])[.. U32((uint)(8 + e.Key.Length)), .. "mdta"u8, .. Encoding.ASCII.GetBytes(e.Key)])]);
        var ilst = Atom("ilst", entries.SelectMany((e, i) =>
            Atom(U32((uint)(i + 1)), Atom("data", [.. U32(1), .. U32(0), .. Encoding.UTF8.GetBytes(e.Value)]))).ToArray());
        var meta = Atom("meta", [.. hdlr, .. keys, .. ilst]);

        return [.. Atom("ftyp", [.. "qt  "u8, .. U32(0), .. "qt  "u8]), .. Atom("moov", [.. mvhd, .. Atom("trak", tkhd), .. meta])];
    }

    private static byte[] Atom(string type, byte[] body) => Atom(Encoding.ASCII.GetBytes(type), body);
    private static byte[] Atom(byte[] type, byte[] body) => [.. U32((uint)(8 + body.Length)), .. type, .. body];

    private static byte[] U16(ushort value) { var b = new byte[2]; BinaryPrimitives.WriteUInt16BigEndian(b, value); return b; }
    private static byte[] U32(uint value) { var b = new byte[4]; BinaryPrimitives.WriteUInt32BigEndian(b, value); return b; }

    /// <summary>A real video a computer can play: two seconds of H.264, 320 by 180, red on the left and orange on the right.</summary>
    public static readonly byte[] PlayableVideo = Convert.FromBase64String(
        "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");
}
