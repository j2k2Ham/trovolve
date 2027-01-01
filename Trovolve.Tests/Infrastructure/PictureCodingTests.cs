using ImageMagick;
using Trovolve.Desktop.Imaging;
using Trovolve.Domain.Imaging;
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
            // Nor does sharing it out over the cores change a byte.
            await Assert.That(Pixels.Resize(picture, width, height, toWidth, toHeight, CancellationToken.None).AsSpan().SequenceEqual(plain)).IsTrue();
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

    /// <summary>A decoder that says how large a picture is before decoding it, and notes how many it has decoding at once.</summary>
    private sealed class Large((int Width, int Height)? says, TaskCompletionSource? hold = null, bool inOnePiece = false) : IPictureDecoder
    {
        private readonly Lock _counting = new();
        private int _decoding;

        /// <summary>The most pictures it was decoding at once.</summary>
        public int Most { get; private set; }

        /// <summary>How many it has begun to decode.</summary>
        public int Begun { get; private set; }

        /// <inheritdoc />
        public IReadOnlyList<string> Names => ["Large"];

        /// <inheritdoc />
        public (int Width, int Height)? SizeOf(byte[] picture, PictureFormat format) => says;

        /// <inheritdoc />
        public long LargestPiece(byte[] picture, PictureFormat format) => inOnePiece && says is var (across, down) ? (long)across * down : 0;

        /// <inheritdoc />
        public async Task<DecodedPicture> DecodeAsync(byte[] picture, PictureFormat format, CancellationToken ct)
        {
            lock (_counting)
            {
                Begun++;
                Most = Math.Max(Most, ++_decoding);
            }
            try
            {
                if (hold is not null) await hold.Task.WaitAsync(ct);
                await Task.Delay(5, ct);
                if (format == PictureFormat.Gif) throw new UnreadableImageException("Broken.");
                return new DecodedPicture(1024, 2, new byte[1024 * 2 * 3]);
            }
            finally
            {
                lock (_counting) _decoding--;
            }
        }
    }

    private static readonly byte[] AJpeg = [0xFF, 0xD8, 0xFF, 0xE0, .. new byte[32]], AGif = [.. "GIF89a"u8, .. new byte[32]];

    /// <summary>A phone's own naming of what is in a picture: says what it was told to, and notes the pictures it was shown.</summary>
    private sealed class StandInLabeler(IReadOnlyList<string>? says) : IPictureLabeler
    {
        /// <summary>The pictures shown to it.</summary>
        public List<DecodedPicture> Shown { get; } = [];

        /// <inheritdoc />
        public Task<IReadOnlyList<string>?> LabelsAsync(DecodedPicture picture, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            Shown.Add(picture);
            return Task.FromResult(says);
        }
    }

    [Test]
    public async Task What_Is_In_A_Picture_Is_Named_By_The_Phone_From_The_Reduced_Picture(CancellationToken ct)
    {
        var labeler = new StandInLabeler(["dog", "beach"]);
        var analyzer = new PictureAnalyzer(new Large(null), labeler);
        await Assert.That(analyzer.LabelsPictures).IsTrue();
        await Assert.That((await analyzer.AnalyzeAsync(new MemoryStream(AJpeg), ct)).Labels!).IsEquivalentTo(["dog", "beach"], CollectionOrdering.Matching);
        // At the size it is measured at, not whole, and once.
        await Assert.That(labeler.Shown.Select(p => (p.Width, p.Height))).IsEquivalentTo([(ImageFingerprint.WorkEdge, 1)]);
        // Shown in the viewer, or measured alone, a picture is not labelled again.
        await Assert.That((await analyzer.MeasureAsync(new MemoryStream(AJpeg), ct)).Labels).IsNull();
        await analyzer.RenderJpegAsync(new MemoryStream(AJpeg), 100, ct);
        await Assert.That(labeler.Shown.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_Phone_That_Cannot_Label_Yet_Leaves_The_Picture_Unlabelled_And_A_Computer_Labels_None(CancellationToken ct)
    {
        var notYet = new PictureAnalyzer(new Large(null), new StandInLabeler(null));
        await Assert.That(notYet.LabelsPictures).IsTrue();
        await Assert.That((await notYet.AnalyzeAsync(new MemoryStream(AJpeg), ct)).Labels).IsNull();
        var computer = new PictureAnalyzer(new Large(null));
        await Assert.That(computer.LabelsPictures).IsFalse();
        await Assert.That((await computer.AnalyzeAsync(new MemoryStream(AJpeg), ct)).Labels).IsNull();
    }

    [Test]
    [Arguments(24, 4)]      // four of 24 megapixels fit in 100
    [Arguments(48, 2)]
    [Arguments(200, 1)]     // more than there is room for, and so by itself
    public async Task Only_As_Many_Pictures_Are_Decoded_At_Once_As_There_Is_Room_For(int megapixels, int atOnce, CancellationToken ct)
    {
        var decoder = new Large((megapixels * 1000, 1000));
        var analyzer = new PictureAnalyzer(decoder, room: new DecodingRoom(100_000_000));
        await Task.WhenAll(Enumerable.Range(0, 12).Select(i => i % 2 == 0
            ? analyzer.AnalyzeAsync(new MemoryStream(AJpeg), ct)
            : (Task)analyzer.RenderJpegAsync(new MemoryStream(AJpeg), 100, ct)));
        await Assert.That((decoder.Begun, decoder.Most)).IsEqualTo((12, atOnce));
    }

    [Test]
    [Arguments(63, 1)]
    [Arguments(24, 1)]      // two would fit in 50, were they in small tiles
    [Arguments(12, 2)]
    [Arguments(8, 3)]       // never more than 25 megapixels of such pieces at once
    public async Task A_Picture_Decoded_In_One_Piece_Takes_Twice_The_Room(int megapixels, int atOnce, CancellationToken ct)
    {
        var decoder = new Large((megapixels * 1000, 1000), inOnePiece: true);
        var analyzer = new PictureAnalyzer(decoder, room: new DecodingRoom(DecodingRoom.OnAPhone));
        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => analyzer.AnalyzeAsync(new MemoryStream(AJpeg), ct)));
        await Assert.That((decoder.Begun, decoder.Most)).IsEqualTo((6, atOnce));
        // One is no less refused for being too large.
        await Assert.That(async () => await new PictureAnalyzer(new Large((16_320, 12_240), inOnePiece: true), room: new DecodingRoom(DecodingRoom.OnAPhone)).AnalyzeAsync(new MemoryStream(AJpeg), ct))
            .ThrowsExactly<UnreadableImageException>();
    }

    [Test]
    [Arguments(3_500_000_000, 3)]   // an iPhone 18 Pro Max
    [Arguments(2_000_000_000, 2)]
    [Arguments(0, 2)]               // a simulator, which does not say
    public async Task An_IPhone_With_Memory_To_Spare_Decodes_Three_Photos_At_Once_And_Takes_None_Larger(long memory, int atOnce, CancellationToken ct)
    {
        var decoder = new Large((24_400, 1000));
        var analyzer = new PictureAnalyzer(decoder, room: DecodingRoom.OnAnIPhone(memory));
        await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => analyzer.AnalyzeAsync(new MemoryStream(AJpeg), ct)));
        await Assert.That((decoder.Begun, decoder.Most)).IsEqualTo((12, atOnce));
        await new PictureAnalyzer(new Large((10_000, 10_000)), room: DecodingRoom.OnAnIPhone(memory)).AnalyzeAsync(new MemoryStream(AJpeg), ct);
        await Assert.That(async () => await new PictureAnalyzer(new Large((10_001, 10_000)), room: DecodingRoom.OnAnIPhone(memory)).AnalyzeAsync(new MemoryStream(AJpeg), ct))
            .ThrowsExactly<UnreadableImageException>();
    }

    [Test]
    public async Task A_Picture_Too_Large_For_A_Phone_To_Hold_Is_Refused_Before_It_Is_Decoded(CancellationToken ct)
    {
        // 63 megapixels, the largest an iPhone takes, is decoded; 200, as some other phones take, would end the app.
        await new PictureAnalyzer(new Large((16_000, 3_940)), room: new DecodingRoom(DecodingRoom.OnAPhone)).AnalyzeAsync(new MemoryStream(AJpeg), ct);
        var decoder = new Large((16_320, 12_240));
        var refused = await Assert.ThrowsExactlyAsync<UnreadableImageException>(
            () => new PictureAnalyzer(decoder, room: new DecodingRoom(DecodingRoom.OnAPhone)).AnalyzeAsync(new MemoryStream(AJpeg), ct));
        await Assert.That((refused!.Message, decoder.Begun)).IsEqualTo(("The picture has 199 megapixels, more than this device has the memory to decode.", 0));
    }

    [Test]
    public async Task Room_Is_Given_Back_By_A_Picture_That_Cannot_Be_Read_And_By_One_Given_Up_While_It_Waited(CancellationToken ct)
    {
        var hold = new TaskCompletionSource();
        var decoder = new Large((60_000, 1000), hold);
        var analyzer = new PictureAnalyzer(decoder, room: new DecodingRoom(100_000_000));
        var broken = analyzer.AnalyzeAsync(new MemoryStream(AGif), ct);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        // The second has part of the room it needs when it is given up, the third none of it.
        var givenUp = new[] { analyzer.AnalyzeAsync(new MemoryStream(AJpeg), stop.Token), analyzer.AnalyzeAsync(new MemoryStream(AJpeg), stop.Token) };
        await stop.CancelAsync();
        foreach (var one in givenUp) await Assert.ThrowsAsync<OperationCanceledException>(() => one);
        hold.SetResult();
        await Assert.ThrowsExactlyAsync<UnreadableImageException>(() => broken);

        await Assert.That((await analyzer.AnalyzeAsync(new MemoryStream(AJpeg), ct)).Width).IsEqualTo(1024);
        await Assert.That((decoder.Begun, decoder.Most)).IsEqualTo((2, 1));
    }

    [Test]
    public async Task A_Decoder_That_Does_Not_Say_How_Large_A_Picture_Is_Decodes_Without_Waiting(CancellationToken ct)
    {
        IPictureDecoder says = new TwoWays();
        await Assert.That(says.SizeOf(AJpeg, PictureFormat.Jpeg)).IsNull();
        var hold = new TaskCompletionSource();
        var decoder = new Large(null, hold);
        var analyzer = new PictureAnalyzer(decoder, room: new DecodingRoom(1));
        var all = Enumerable.Range(0, 3).Select(_ => analyzer.AnalyzeAsync(new MemoryStream(AJpeg), ct)).ToList();
        await Assert.That(decoder.Begun).IsEqualTo(3);
        hold.SetResult();
        await Task.WhenAll(all);
    }

    /// <summary>A decoder that fails so many times before it reads anything, and notes how much time was left between.</summary>
    private class Failing(int times, Func<Exception> how) : IPictureDecoder
    {
        /// <summary>How many times it was asked.</summary>
        public int Asked { get; private set; }

        /// <inheritdoc />
        public IReadOnlyList<string> Names => ["Failing"];

        /// <inheritdoc />
        public (int Width, int Height)? SizeOf(byte[] picture, PictureFormat format) => (2, 1);

        /// <inheritdoc />
        public Task<DecodedPicture> DecodeAsync(byte[] picture, PictureFormat format, CancellationToken ct)
            => ++Asked <= times ? Task.FromException<DecodedPicture>(how()) : Task.FromResult(new DecodedPicture(2, 1, new byte[6]));
    }

    /// <summary>One that always fails in its main way, and has another for the second time.</summary>
    /// <param name="otherwise">What it reads in the other.</param>
    private sealed class FailingWithAnotherWay(DecodedPicture otherwise) : Failing(int.MaxValue, () => new FailedDecoderException("Stalled.")), IPictureDecoder
    {
        /// <inheritdoc />
        public Task<DecodedPicture> DecodeAgainAsync(byte[] picture, PictureFormat format, CancellationToken ct) => Task.FromResult(otherwise);
    }

    /// <summary>A clock whose timers wait until the test lets them go off, noting how long each was to be.</summary>
    private sealed class HeldClock : TimeProvider
    {
        private readonly TaskCompletionSource<Action> _set = new();

        /// <summary>How long the timer was set for.</summary>
        public TimeSpan Due { get; private set; }

        /// <summary>Waits for a timer to be set.</summary>
        public Task<Action> SetAsync(CancellationToken ct) => _set.Task.WaitAsync(ct);

        /// <inheritdoc />
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Due = dueTime;
            _set.TrySetResult(() => callback(state));
            return System.CreateTimer(_ => { }, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }
    }

    [Test]
    public async Task A_Picture_That_Fails_On_A_Phone_Is_Tried_Once_More_A_Few_Seconds_Later_With_Its_Room_Given_Back_Meanwhile(CancellationToken ct)
    {
        var clock = new HeldClock();
        var room = new DecodingRoom(1);
        var decoder = new Failing(1, () => new UnreadableImageException("Not now."));
        var reading = new PictureAnalyzer(decoder, room: room, secondTry: clock).AnalyzeAsync(new MemoryStream(AJpeg), ct);
        var goOff = await clock.SetAsync(ct);
        await Assert.That((clock.Due, decoder.Asked, reading.IsCompleted)).IsEqualTo((PictureAnalyzer.SecondTryAfter, 1, false));
        // Another picture that needs all the room there is does not wait for it.
        await room.WithAsync(1, () => Task.FromResult(0), ct);
        goOff();
        await Assert.That(((await reading).Width, decoder.Asked)).IsEqualTo((2, 2));
    }

    [Test]
    public async Task The_Second_Try_May_Go_Another_Way_And_The_First_Never_Does(CancellationToken ct)
    {
        var decoder = new FailingWithAnotherWay(new DecodedPicture(3, 1, new byte[9]) { ReadBy = "otherwise" });
        var read = await new PictureAnalyzer(decoder, secondTry: new HurriedClock(1000)).AnalyzeAsync(new MemoryStream(AJpeg), ct);
        await Assert.That((read.Width, read.ReadBy, decoder.Asked)).IsEqualTo((3, "otherwise", 1));
        // On a computer there is no second try, and so no other way.
        await Assert.ThrowsExactlyAsync<FailedDecoderException>(() => new PictureAnalyzer(decoder).AnalyzeAsync(new MemoryStream(AJpeg), ct));
    }

    [Test]
    public async Task A_Picture_Read_At_Once_Is_Read_Once(CancellationToken ct)
    {
        // The clock is never let go off, so a wait would never end.
        var decoder = new Failing(0, () => new UnreadableImageException("Never."));
        await Assert.That((await new PictureAnalyzer(decoder, secondTry: new HeldClock()).AnalyzeAsync(new MemoryStream(AJpeg), ct)).Width).IsEqualTo(2);
        await Assert.That(decoder.Asked).IsEqualTo(1);
    }

    [Test]
    public async Task A_Picture_That_Fails_Twice_Is_Unreadable_And_On_A_Computer_Once_Is_Enough(CancellationToken ct)
    {
        var phone = new Failing(2, () => new UnreadableImageException("Broken."));
        var failed = await Assert.ThrowsExactlyAsync<UnreadableImageException>(
            () => new PictureAnalyzer(phone, secondTry: new HurriedClock(1000)).RenderJpegAsync(new MemoryStream(AJpeg), 100, ct));
        await Assert.That((failed!.Message, phone.Asked)).IsEqualTo(("Broken.", 2));
        var computer = new Failing(1, () => new UnreadableImageException("Broken."));
        await Assert.ThrowsExactlyAsync<UnreadableImageException>(() => new PictureAnalyzer(computer).AnalyzeAsync(new MemoryStream(AJpeg), ct));
        await Assert.That(computer.Asked).IsEqualTo(1);
    }

    [Test]
    public async Task What_Another_Try_Cannot_Change_Is_Not_Tried_Again(CancellationToken ct)
    {
        // One that waits for a part of the system, and one too large to decode at all.
        var waits = new Failing(1, () => new WaitingPictureException(SystemPart.HevcVideoExtensions));
        await Assert.ThrowsExactlyAsync<WaitingPictureException>(() => new PictureAnalyzer(waits, secondTry: new HeldClock()).AnalyzeAsync(new MemoryStream(AJpeg), ct));
        await Assert.That(waits.Asked).IsEqualTo(1);
        var large = new Large((16_320, 12_240));
        await Assert.ThrowsExactlyAsync<UnreadableImageException>(
            () => new PictureAnalyzer(large, room: new DecodingRoom(DecodingRoom.OnAPhone), secondTry: new HeldClock()).AnalyzeAsync(new MemoryStream(AJpeg), ct));
        await Assert.That(large.Begun).IsEqualTo(0);
    }

    [Test]
    [Arguments(1)]
    [Arguments(2)]
    [Arguments(3)]
    [Arguments(4)]
    [Arguments(5)]
    [Arguments(6)]
    [Arguments(7)]
    [Arguments(8)]
    [Arguments(9)]      // no way EXIF knows: as it is stored
    public async Task A_Drawn_Picture_Is_Turned_As_Turning_It_Pixel_By_Pixel_Does(int orientation)
    {
        // Less than one core's share of rows, one and a few over, and one row or column alone.
        foreach (var (width, height) in new[] { (5, 3), (37, 50), (64, 32), (1, 40), (40, 1) })
        {
            var drawn = new byte[width * height * 4];
            new Random(orientation).NextBytes(drawn);
            var (across, down) = orientation is >= 5 and <= 8 ? (height, width) : (width, height);
            var expected = new byte[across * down * 3];
            for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                {
                    var (right, below) = orientation switch
                    {
                        2 => (width - 1 - x, y), 3 => (width - 1 - x, height - 1 - y), 4 => (x, height - 1 - y),
                        5 => (y, x), 6 => (height - 1 - y, x), 7 => (height - 1 - y, width - 1 - x), 8 => (y, width - 1 - x), _ => (x, y),
                    };
                    drawn.AsSpan((y * width + x) * 4, 3).CopyTo(expected.AsSpan((below * across + right) * 3));
                }
            await Assert.That(Turned(drawn, width, height, orientation).Rgb.AsSpan().SequenceEqual(expected)).IsTrue();
        }
    }

    [Test]
    public async Task A_Picture_Nothing_Was_Drawn_Of_Is_Told_From_One_With_A_Single_Pixel()
    {
        var drawn = new byte[40 * 50 * 4];
        await Assert.That(Turned(drawn, 40, 50, 1).Anything).IsFalse();
        // The last one: how see-through it is, and not its colour, says it was drawn.
        drawn[^1] = 1;
        await Assert.That(Turned(drawn, 40, 50, 6).Anything).IsTrue();
    }

    private static (byte[] Rgb, bool Anything) Turned(byte[] drawn, int width, int height, int orientation)
    {
        var rgb = Pixels.Upright(width, height, orientation, (from, to, bytes) => Buffer.BlockCopy(drawn, from * width * 4, to, 0, bytes), out var anything);
        return (rgb, anything);
    }

    [Test]
    public async Task Pixels_Of_Four_Bytes_Are_Kept_Without_How_See_Through_Each_Is()
    {
        var rgb = new byte[6];
        Pixels.WithoutAlpha([1, 2, 3, 255, 4, 5, 6, 0], rgb);
        await Assert.That(rgb).IsEquivalentTo(new byte[] { 1, 2, 3, 4, 5, 6 }, CollectionOrdering.Matching);
        // Several at once come out as one at a time, however many are left over, and nothing past them is touched.
        for (var pixels = 0; pixels < 40; pixels++)
        {
            var rgba = Enumerable.Range(0, pixels * 4).Select(i => (byte)(i * 7 + 1)).ToArray();
            var kept = Enumerable.Repeat((byte)99, pixels * 3 + 5).ToArray();
            Pixels.WithoutAlpha(rgba, kept.AsSpan(0, pixels * 3));
            await Assert.That(kept.SequenceEqual([.. rgba.Where((_, i) => i % 4 != 3), .. Enumerable.Repeat((byte)99, 5)])).IsTrue().Because($"{pixels} pixels");
        }
    }

    // A JPEG with the parts of a profile given, each with its number and how many it says there are, after a segment of another kind.
    private static byte[] WithParts(params (byte Number, byte Of, byte[] Bytes)[] parts)
        => [0xFF, 0xD8, 0xFF, 0xE1, 0, 6, 1, 2, 3, 4,
            .. parts.SelectMany(p => (byte[])[0xFF, 0xE2, (byte)((p.Bytes.Length + 16) >> 8), (byte)(p.Bytes.Length + 16), .. "ICC_PROFILE\0"u8, p.Number, p.Of, .. p.Bytes]),
            // As cameras add of their own under the same marker; then the picture's data, after which nothing is looked for.
            0xFF, 0xE2, 0, 6, .. "MPF\0"u8, 0xFF, 0xE2, 0, 22, .. "urn:iso:std:iso:ts:2"u8, 0xFF, 0xDA, 0, 2, 9, 9];

    [Test]
    public async Task A_Jpegs_Colour_Profile_Is_Read_Whole_From_The_Parts_It_Is_Kept_In()
    {
        await Assert.That(JpegProfile.Of(WithParts((1, 1, [1, 2, 3])))!).IsEquivalentTo(new byte[] { 1, 2, 3 }, CollectionOrdering.Matching);
        // A long one is kept in several, in whatever order.
        await Assert.That(JpegProfile.Of(WithParts((2, 3, [3, 4]), (3, 3, [5]), (1, 3, [1, 2])))!).IsEquivalentTo(new byte[] { 1, 2, 3, 4, 5 }, CollectionOrdering.Matching);
        // Any segment may have bytes of 0xFF before it, only to fill room.
        var filled = WithParts((1, 1, [7, 8])).ToList();
        filled.InsertRange(10, [0xFF, 0xFF, 0xFF]);
        await Assert.That(JpegProfile.Of([.. filled])!).IsEquivalentTo(new byte[] { 7, 8 }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_Jpegs_Colour_Profile_Is_Taken_Out_Of_It()
    {
        // Whatever number of parts it is in; the rest is left as it was.
        byte[] colours = ColorProfiles.AdobeRGB1998.ToByteArray()!;
        await Assert.That(JpegProfile.TakenOut(Beginning(3, (2, 2, colours[100..]), (1, 2, colours[..100])), out var own)!).IsEquivalentTo(Beginning(3), CollectionOrdering.Matching);
        byte[] teal = [0, 128, 128], converted = [0, 128, 128];
        await Assert.That(own!.TryConvert(converted, converted)).IsTrue();
        await Assert.That(converted.SequenceEqual(teal)).IsFalse();
        // A grey picture may carry either kind.
        await Assert.That(JpegProfile.TakenOut(Beginning(1, (1, 1, colours)), out _)!).IsEquivalentTo(Beginning(1), CollectionOrdering.Matching);
        await Assert.That(JpegProfile.TakenOut(Beginning(1, (1, 1, Grey())), out own)!).IsEquivalentTo(Beginning(1), CollectionOrdering.Matching);
        await Assert.That(own!.IsGrey).IsTrue();
    }

    [Test]
    public async Task A_Jpeg_Whose_Colours_Its_Profile_Cannot_Tell_Is_Left_As_It_Is()
    {
        byte[] colours = ColorProfiles.AdobeRGB1998.ToByteArray()!;
        foreach (var (what, jpeg) in new (string, byte[])[]
        {
            ("no profile", Beginning(3)),
            ("a profile that cannot be read", Beginning(3, (1, 1, [1, 2, 3]))),
            ("a printer's four inks, with a profile of three colours", Beginning(4, (1, 1, colours))),
            ("colours, with a grey profile", Beginning(3, (1, 1, Grey()))),
            ("a picture that does not say what it has", WithParts((1, 1, colours))),
            ("a beginning cut short", [.. WithParts((1, 1, colours))[..^6], 0xFF, 0xC0, 0, 4, 8, 0, 0xFF, 0xDA, 0, 2, 9, 9]),
            ("tables alone, whose markers lie among those of beginnings", [.. WithParts((1, 1, colours))[..^6],
                .. new byte[] { 0xC4, 0xC8, 0xCC }.SelectMany(marker => (byte[])[0xFF, marker, 0, 8, 8, 0, 4, 0, 4, 3]), 0xFF, 0xDA, 0, 2, 9, 9]),
        })
        {
            await Assert.That(JpegProfile.TakenOut(jpeg, out var own)).IsNull().Because(what);
            await Assert.That(own).IsNull().Because(what);
        }
    }

    // A JPEG with the parts of a profile given, whose picture has as many numbers for each pixel as asked.
    private static byte[] Beginning(byte channels, params (byte Number, byte Of, byte[] Bytes)[] parts)
        => [.. WithParts(parts)[..^6], 0xFF, 0xC2, 0, 8, 8, 0, 4, 0, 4, channels, 0xFF, 0xDA, 0, 2, 9, 9];

    private static byte[] Grey() => TestProfiles.Holding([("kTRC", TestProfiles.Curve())], colours: "GRAY");

    [Test]
    public async Task A_Jpeg_With_No_Whole_Colour_Profile_Says_None()
    {
        var whole = WithParts((1, 1, new byte[40]));
        foreach (var (what, bytes) in new (string, byte[])[]
        {
            ("none in it", WithParts()),
            ("a part missing", WithParts((1, 2, [1]))),
            ("a part twice", WithParts((1, 2, [1]), (1, 2, [1]))),
            ("a part numbered past the last", WithParts((3, 2, [1]), (1, 2, [1]))),
            ("a part numbered nought", WithParts((0, 1, [1]))),
            ("parts that do not agree how many there are", WithParts((1, 2, [1]), (2, 3, [2]))),
            ("cut short inside it", whole[..40]),
            ("cut short before the length of a segment", whole[..13]),
            ("a segment shorter than its own length", [0xFF, 0xD8, 0xFF, 0xE2, 0, 1, 0xFF, 0xE2]),
            ("something else where a segment should be", [0xFF, 0xD8, 0, 0, 0, 0, 0, 0]),
            ("no JPEG", [.. "GIF89a"u8, .. new byte[20]]),
            ("no JPEG, though it begins as one", [0xFF, 0xD9, .. whole[2..]]),
            ("next to nothing", [0xFF]),
            ("nothing but bytes that fill room", [0xFF, 0xD8, .. Enumerable.Repeat((byte)0xFF, 20)]),
        })
            await Assert.That(JpegProfile.Of(bytes)).IsNull().Because(what);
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
