using ImageMagick;
using Trovolve.Desktop.Imaging;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;
using Trovolve.Infrastructure.Imaging;

namespace Trovolve.Tests.Infrastructure;

/// <summary>What every computer does alike once the system has decoded a picture: resizing, writing JPEG, reading a JPEG's quality.</summary>
public class PictureCodingTests
{
    // A picture with detail everywhere, different for each seed.
    private static byte[] Noise(int seed, int width, int height)
    {
        var rgb = new byte[width * height * 3];
        new Random(seed).NextBytes(rgb);
        return rgb;
    }

    // A smooth picture, as photos mostly are.
    private static byte[] Smooth(int width, int height)
    {
        var rgb = new byte[width * height * 3];
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                for (var c = 0; c < 3; c++)
                    rgb[(y * width + x) * 3 + c] = (byte)(128 + 100 * Math.Sin(x / 17.0 + c) * Math.Cos(y / 23.0 - c));
        return rgb;
    }

    // The JPEG decoded by Magick, as the pixels any browser would show.
    private static byte[] Decoded(byte[] jpeg, out uint width, out uint height)
    {
        using var image = new MagickImage(jpeg);
        (width, height) = (image.Width, image.Height);
        return image.GetPixels().ToByteArray(PixelMapping.RGB)!;
    }

    private static double MeanError(byte[] a, byte[] b) => a.Zip(b, (x, y) => Math.Abs(x - y)).Average();

    [Test]
    public async Task Each_Pixel_Reduced_Is_The_Average_Of_What_It_Covers_And_One_Enlarged_Takes_The_Colour_It_Falls_In()
    {
        byte[] square = [0, 0, 0, 100, 100, 100, 200, 200, 200, 60, 60, 60];
        await Assert.That(Pixels.Resize(square, 2, 2, 1, 1)).IsEquivalentTo((byte[])[90, 90, 90], CollectionOrdering.Matching);
        // A third of the way: each new pixel takes two parts of one old and one of the next.
        byte[] row = [0, 0, 0, 90, 90, 90, 180, 180, 180];
        await Assert.That(Pixels.Resize(row, 3, 1, 2, 1)).IsEquivalentTo((byte[])[30, 30, 30, 150, 150, 150], CollectionOrdering.Matching);
        await Assert.That(Pixels.Resize([10, 20, 30], 1, 1, 2, 2)).IsEquivalentTo((byte[])[10, 20, 30, 10, 20, 30, 10, 20, 30, 10, 20, 30], CollectionOrdering.Matching);
        // The same size is the same picture, a copy of it.
        await Assert.That(Pixels.Resize(square, 2, 2, 2, 2)).IsEquivalentTo(square, CollectionOrdering.Matching);
    }

    [Test]
    [Arguments(4032, 3024, 512, 384)]   // an iPhone's picture, as the scan reduces it
    [Arguments(3024, 4032, 384, 512)]
    [Arguments(512, 384, 320, 240)]     // then its preview and its grid
    [Arguments(512, 384, 32, 32)]
    [Arguments(1001, 667, 512, 341)]    // sizes that divide into nothing evenly
    [Arguments(37, 29, 7, 5)]
    [Arguments(33, 1, 5, 1)]
    [Arguments(5, 40, 1, 3)]
    [Arguments(3, 2, 17, 11)]           // larger, as a small picture is for its grid
    [Arguments(20, 300, 32, 32)]        // larger one way and smaller the other
    public async Task A_Picture_Reduced_Fast_Is_The_Plain_Reduction_Byte_For_Byte(int width, int height, int toWidth, int toHeight)
    {
        var white = new byte[width * height * 3];
        white.AsSpan().Fill(255);
        foreach (var picture in new[] { Noise(width, width, height), Smooth(width, height), white })
        {
            var plain = Pixels.Resize(picture, width, height, toWidth, toHeight, fast: false);
            var fast = Pixels.Resize(picture, width, height, toWidth, toHeight, fast: true);
            await Assert.That(plain.Length).IsEqualTo(toWidth * toHeight * 3);
            await Assert.That(fast.AsSpan().SequenceEqual(plain)).IsTrue();
            // What the program itself asks for is the same, whichever this computer can do.
            await Assert.That(Pixels.Resize(picture, width, height, toWidth, toHeight).AsSpan().SequenceEqual(plain)).IsTrue();
        }
    }

    [Test]
    [Arguments(90, 1.5)]
    [Arguments(40, 4.0)]
    public async Task A_Jpeg_Written_Shows_The_Picture_As_Closely_As_Its_Quality_Allows(int quality, double meanError)
    {
        // Not a multiple of 8 either way, so the blocks at the edges repeat the last row and column.
        var picture = Smooth(101, 67);
        var jpeg = JpegWriter.Write(picture, 101, 67, quality);
        var shown = Decoded(jpeg, out var width, out var height);

        await Assert.That((width, height)).IsEqualTo((101u, 67u));
        await Assert.That(MeanError(picture, shown)).IsLessThan(meanError);
    }

    [Test]
    [Arguments(320, 240, 82, 8)]      // a preview
    [Arguments(333, 170, 88, 40)]
    [Arguments(100, 100, 100, 127)]   // nothing but detail, at the finest
    [Arguments(64, 64, 1, 127)]
    [Arguments(7, 5, 82, 20)]         // smaller than a block
    public async Task A_Jpeg_Written_Fast_Is_The_Plain_One_Byte_For_Byte(int width, int height, int quality, int noise)
    {
        var random = new Random(191);
        var picture = new byte[width * height * 3];
        for (var i = 0; i < picture.Length; i++) picture[i] = (byte)Math.Clamp(128 + 80 * Math.Sin(i / 97.0) + random.Next(-noise, noise + 1), 0, 255);

        var plain = JpegWriter.Write(picture, width, height, quality, fast: false);
        await Assert.That(JpegWriter.Write(picture, width, height, quality, fast: true).AsSpan().SequenceEqual(plain)).IsTrue();
        await Assert.That(JpegWriter.Write(picture, width, height, quality).AsSpan().SequenceEqual(plain)).IsTrue();
    }

    [Test]
    public async Task A_Quality_Outside_One_To_A_Hundred_Is_Held_To_Them()
    {
        var picture = Smooth(16, 16);
        await Assert.That(JpegWriter.Write(picture, 16, 16, 0)).IsEquivalentTo(JpegWriter.Write(picture, 16, 16, 1), CollectionOrdering.Matching);
        await Assert.That(JpegWriter.Write(picture, 16, 16, 250)).IsEquivalentTo(JpegWriter.Write(picture, 16, 16, 100), CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_Picture_Of_Fine_Detail_And_Of_A_Single_Pixel_Are_Written_As_Jpegs_Every_Decoder_Reads()
    {
        // Detail in every block, then a block whose only detail is its finest (runs of zeros longer than sixteen).
        var noise = Noise(1, 40, 24);
        var checks = new byte[8 * 8 * 3];
        for (var i = 0; i < 64; i++) checks.AsSpan(i * 3, 3).Fill((byte)(((i / 8) + i) % 2 == 0 ? 0 : 255));
        foreach (var (rgb, width, height) in new[] { (noise, 40, 24), (checks, 8, 8), ((byte[])[255, 0, 128], 1, 1) })
        {
            var shown = Decoded(JpegWriter.Write(rgb, width, height, 95), out var w, out var h);
            await Assert.That((w, h)).IsEqualTo(((uint)width, (uint)height));
            await Assert.That(MeanError(rgb, shown)).IsLessThan(32);
        }
    }

    [Test]
    public async Task The_Quality_A_Jpeg_Was_Saved_At_Is_Read_From_Its_Luminance_Table()
    {
        var picture = Smooth(64, 48);
        foreach (var quality in new[] { 10, 50, 75, 92, 100 })
            await Assert.That(JpegQuality.Estimate(JpegWriter.Write(picture, 64, 48, quality))).IsEqualTo(quality);
        using var image = new MagickImage(picture, new PixelReadSettings(64, 48, StorageType.Char, PixelMapping.RGB)) { Format = MagickFormat.Jpeg, Quality = 85 };
        await Assert.That(JpegQuality.Estimate(image.ToByteArray())).IsEqualTo(85);
    }

    [Test]
    public async Task A_File_With_No_Luminance_Table_Before_Its_Picture_Has_No_Quality()
    {
        byte[] Segment(byte marker, params byte[] body) => [0xFF, marker, (byte)((body.Length + 2) >> 8), (byte)(body.Length + 2), .. body];
        byte[] Table(byte idAndWidth, int entries) => [idAndWidth, .. Enumerable.Repeat((byte)1, entries)];
        byte[] start = [0xFF, 0xD8];

        await Assert.That(JpegQuality.Estimate([0x89, (byte)'P', (byte)'N', (byte)'G'])).IsNull();
        await Assert.That(JpegQuality.Estimate([0xFF, 0xD8])).IsNull();
        await Assert.That(JpegQuality.Estimate([0xFF, 0x00, 0, 0])).IsNull();
        // The picture's data, or its end, before any table.
        await Assert.That(JpegQuality.Estimate([.. start, .. Segment(0xDA, 0)])).IsNull();
        await Assert.That(JpegQuality.Estimate([.. start, 0xFF, 0xD9, 0, 0])).IsNull();
        // Something other than a segment where one should begin.
        await Assert.That(JpegQuality.Estimate([.. start, 0x12, 0x34, 0, 4, 0, 0])).IsNull();
        // A chrominance table alone, then one cut short, then one that says it runs past the file.
        await Assert.That(JpegQuality.Estimate([.. start, .. Segment(0xDB, Table(0x01, 64))])).IsNull();
        await Assert.That(JpegQuality.Estimate([.. start, .. Segment(0xDB, Table(0x10, 100))])).IsNull();
        await Assert.That(JpegQuality.Estimate([.. start, 0xFF, 0xDB, 0, 200, .. Table(0x00, 64)])).IsNull();
        // A table of two bytes a value, after a chrominance table in the same segment, and after a segment of another kind.
        var wide = (byte[])[0x10, .. JpegWriter.ZigZag.SelectMany(k => new byte[] { 0, JpegWriter.LuminanceTable(60)[k] })];
        await Assert.That(JpegQuality.Estimate([.. start, .. Segment(0xE1, 1, 2, 3), .. Segment(0xDB, [.. Table(0x01, 64), .. wide])])).IsEqualTo(60);
    }

    [Test]
    [Arguments(4032, 3024, 512, 512, 384)]
    [Arguments(3024, 4032, 512, 384, 512)]
    [Arguments(300, 200, 512, 300, 200)]
    [Arguments(10_000, 1, 512, 512, 1)]
    [Arguments(1, 10_000, 512, 1, 512)]
    public async Task Every_Decoder_Decodes_A_Picture_At_The_Same_Size(int width, int height, int maxEdge, int across, int down)
        => await Assert.That(DecodedPicture.Fit(width, height, maxEdge)).IsEqualTo((across, down));

    /// <summary>A decoder that must never be asked: what the analyzer refuses, it refuses first.</summary>
    private sealed class NeverAsked : IPictureDecoder
    {
        /// <inheritdoc />
        public IReadOnlyList<string> Names => ["Never asked"];

        /// <inheritdoc />
        public Task<DecodedPicture> DecodeAsync(byte[] picture, PictureFormat format, CancellationToken ct) => throw new InvalidOperationException("The decoder was asked.");
    }

    /// <summary>A decoder that reads GIFs by its fallback, and everything else its main way.</summary>
    private sealed class TwoWays : IPictureDecoder
    {
        /// <inheritdoc />
        public IReadOnlyList<string> Names => ["Main", "Fallback"];

        /// <inheritdoc />
        public Task<DecodedPicture> DecodeAsync(byte[] picture, PictureFormat format, CancellationToken ct)
            => Task.FromResult(new DecodedPicture(1, 1, [1, 2, 3]) { ReadBy = format == PictureFormat.Gif ? "Fallback" : null, MatchesByPixels = format != PictureFormat.Gif });
    }

    [Test]
    public async Task A_Reading_Is_Named_By_The_Decoders_Main_Way_Whatever_The_Format_Or_By_Its_Fallback(CancellationToken ct)
    {
        var analyzer = new PictureAnalyzer(new TwoWays());
        await Assert.That(analyzer.DecoderNames).IsEquivalentTo(["Main", "Fallback"]);
        async Task<string> ReadBy(byte[] start) => (await analyzer.AnalyzeAsync(new MemoryStream([.. start, .. new byte[32]]), ct)).ReadBy;
        await Assert.That(await ReadBy([0xFF, 0xD8, 0xFF, 0xE0])).IsEqualTo("Main");
        await Assert.That(await ReadBy([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])).IsEqualTo("Main");
        await Assert.That(await ReadBy("GIF89a"u8.ToArray())).IsEqualTo("Fallback");
    }

    [Test]
    public async Task A_Picture_Whose_Pixels_Tell_No_Copies_Is_Measured_And_Previewed_But_Leaves_Nothing_To_Compare(CancellationToken ct)
    {
        var analysis = await new PictureAnalyzer(new TwoWays()).AnalyzeAsync(new MemoryStream([.. "GIF89a"u8, .. new byte[32]]), ct);
        await Assert.That(analysis.Signature).IsNull();
        await Assert.That((analysis.Width, analysis.Height, analysis.Sharpness)).IsEqualTo((1, 1, 0));
        await Assert.That(analysis.ThumbnailJpeg).IsNotEmpty();
    }

    [Test]
    public async Task What_Is_Empty_Or_Not_A_Picture_It_Reads_Is_Refused_Before_The_System_Sees_It(CancellationToken ct)
    {
        var analyzer = new PictureAnalyzer(new NeverAsked());
        var empty = await Assert.ThrowsExactlyAsync<UnreadableImageException>(() => analyzer.AnalyzeAsync(new MemoryStream(), ct));
        await Assert.That(empty!.Message).IsEqualTo("The file is empty.");
        // Text, and a drawing, PostScript and ImageMagick's own scripts, as a file named .jpg could hold them: none is
        // handed to any decoder, which could read other files or run programs.
        foreach (var text in new[] { "not an image at all", "<?xml version=\"1.0\"?><svg xmlns=\"http://www.w3.org/2000/svg\"><image href=\"file:///etc/passwd\"/></svg>",
            "%!PS-Adobe-3.0\n(hello) print", "push graphic-context\nimage over 0,0 0,0 'label:@/etc/passwd'\npop graphic-context" })
        {
            var refused = await Assert.ThrowsExactlyAsync<UnreadableImageException>(() => analyzer.AnalyzeAsync(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text)), ct));
            await Assert.That(refused!.Message).IsEqualTo("It is not a picture Trovolve reads: JPEG, PNG, GIF, BMP, TIFF, WebP or HEIC.");
        }
        await Assert.ThrowsExactlyAsync<UnreadableImageException>(() => analyzer.RenderJpegAsync(new MemoryStream([1, 2, 3, 4]), 100, ct));
    }

    [Test]
    public async Task Nothing_Is_Missing_Where_A_Decoder_Does_Not_Say_So(CancellationToken ct)
    {
        await Assert.That(MagickPictureDecoder.Analyzer.Missing).IsNull();
        await Assert.That(((IImageAnalyzer)new Trovolve.Tests.Application.LabellingAnalyzer()).Missing).IsNull();
    }

    [Test]
    public async Task A_Computer_With_No_Decoder_Trovolve_Uses_Says_So_For_Every_Picture(CancellationToken ct)
    {
        await Assert.That(new UnavailablePictureDecoder().Names).IsEmpty();
        var refused = await Assert.ThrowsExactlyAsync<UnreadableImageException>(() => new UnavailablePictureDecoder().DecodeAsync([0xFF, 0xD8, 0xFF], PictureFormat.Jpeg, ct));
        await Assert.That(refused!.Message).IsEqualTo("Trovolve reads pictures on Windows and on a Mac, with the system's own decoder; this computer has none it can use.");
        await Assert.ThrowsAsync<OperationCanceledException>(() => new UnavailablePictureDecoder().DecodeAsync([], PictureFormat.Jpeg, new CancellationToken(canceled: true)));
    }

    [Test]
    [Arguments(PictureFormat.Heic, false, "Install HEIF Image Extensions from the Microsoft Store to read this kind of HEIC picture.")]
    [Arguments(PictureFormat.Heic, true, null)]
    [Arguments(PictureFormat.WebP, false, "Install Webp Image Extensions from the Microsoft Store to read WebP pictures.")]
    [Arguments(PictureFormat.WebP, true, null)]
    [Arguments(PictureFormat.Avif, false, "Install AV1 Video Extension from the Microsoft Store to read AVIF pictures.")]
    [Arguments(PictureFormat.Avif, true, null)]
    [Arguments(PictureFormat.Jpeg, false, null)]
    public async Task Windows_Says_Which_Extension_To_Install_For_A_Picture_It_Cannot_Read(PictureFormat format, bool readerFound, string? said)
        => await Assert.That(WindowsExtensions.Missing(format, readerFound)).IsEqualTo(said);

    [Test]
    public async Task A_Png_Carries_A_Profile_Only_When_One_Of_Its_Parts_Before_The_Picture_Is_One(CancellationToken ct)
    {
        using var image = new MagickImage(MagickColors.Teal, 4, 4);
        image.Settings.SetDefine("png:exclude-chunks", "sRGB");
        await Assert.That(PngProfile.IsCarried(image.ToByteArray(MagickFormat.Png))).IsFalse();
        image.SetProfile(ColorProfiles.AdobeRGB1998);
        var carrying = image.ToByteArray(MagickFormat.Png);
        await Assert.That(PngProfile.IsCarried(carrying)).IsTrue();
        // Cut short before it, and a part that says it is longer than the whole file.
        await Assert.That(PngProfile.IsCarried(carrying[..33])).IsFalse();
        carrying.AsSpan(8, 4).Fill(0xFF);
        await Assert.That(PngProfile.IsCarried(carrying)).IsFalse();
    }
}
