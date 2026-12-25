using System.Buffers.Binary;
using ImageMagick;
using Trovolve.Domain.Imaging;
using Trovolve.Domain.Services;

namespace Trovolve.Tests.Domain;

/// <summary>
/// A HEIC read by Trovolve itself, all but the HEVC inside it, which a stand-in decodes here to known samples: so the
/// reader is held to the same on every system.
/// </summary>
public class HeifReaderTests
{
    private static DecodedPicture? Read(TestHeif heif, IHevcDecoder hevc, CancellationToken ct) => new HeifReader(hevc).Read(heif.Write(), ct);

    // Greys that say where in the photo they are, so that a picture put together or turned wrongly shows: ten for each
    // column and one for each row, whatever tile they come from.
    private static StandInHevc Placed(TestHeif heif) => new((image, tile) =>
    {
        int left = tile % heif.Grid.Across * image.Width, top = tile / heif.Grid.Across * image.Height;
        var luma = Enumerable.Range(0, image.Width * image.Height).Select(i => (byte)(10 * (left + i % image.Width) + top + i / image.Width)).ToArray();
        return StandInHevc.Even(image.Width, image.Height, 0, 128, 128) with { Luma = luma };
    });

    // The greys of a picture, a row to a line.
    private static string Rows(DecodedPicture picture)
        => string.Join('\n', Enumerable.Range(0, picture.Height).Select(y => string.Join(' ', Enumerable.Range(0, picture.Width).Select(x => $"{picture.Rgb[(y * picture.Width + x) * 3]:00}"))));

    [Test]
    public async Task A_Photo_Is_Put_Together_From_Its_Tiles_And_What_Hangs_Over_Its_Edges_Left_Out(CancellationToken ct)
    {
        var heif = new TestHeif { Size = (6, 3), Tile = (4, 2), Grid = (2, 2) };
        var hevc = Placed(heif);
        var picture = Read(heif, hevc, ct)!;
        await Assert.That((picture.Width, picture.Height, picture.ReadBy, picture.MatchesByPixels)).IsEqualTo((6, 3, (string?)null, true));
        await Assert.That(Rows(picture)).IsEqualTo("00 10 20 30 40 50\n01 11 21 31 41 51\n02 12 22 32 42 52");
        // Each tile, with its settings, the parts of both after start codes.
        await Assert.That(hevc.Asked.Select(a => Convert.ToHexString(a.ParameterSets) + "-" + Convert.ToHexString(a.Picture)))
            .IsEquivalentTo(Enumerable.Range(0, 4).Select(t => $"00000001070000000108-000000010{t}"), CollectionOrdering.Matching);
    }

    [Test]
    [Arguments(0, null, "00 10 20\n01 11 21")]
    [Arguments(1, null, "20 21\n10 11\n00 01")]
    [Arguments(2, null, "21 11 01\n20 10 00")]
    [Arguments(3, null, "01 00\n11 10\n21 20")]
    // Mirrored after it is turned: top and bottom, then left and right.
    [Arguments(0, 0, "01 11 21\n00 10 20")]
    [Arguments(0, 1, "20 10 00\n21 11 01")]
    [Arguments(1, 0, "00 01\n10 11\n20 21")]
    [Arguments(1, 1, "21 20\n11 10\n01 00")]
    public async Task A_Photo_Is_Turned_And_Mirrored_The_Right_Way_Up(int quarters, int? axis, string expected, CancellationToken ct)
    {
        var heif = new TestHeif { Size = (3, 2), Tile = (2, 2), Boxes = [TestHeif.Turned(quarters)] };
        if (axis is not null) heif.Boxes.Add(TestHeif.Mirrored(axis.Value));
        var picture = Read(heif, Placed(heif), ct)!;
        await Assert.That(Rows(picture)).IsEqualTo(expected);
        await Assert.That((picture.Width, picture.Height)).IsEqualTo(quarters % 2 == 0 ? (3, 2) : (2, 3));
    }

    [Test]
    public async Task A_Photo_Mirrored_Before_It_Is_Turned_Is_Read_In_That_Order(CancellationToken ct)
    {
        var heif = new TestHeif { Size = (3, 2), Tile = (2, 2), Boxes = [TestHeif.Mirrored(1), TestHeif.Turned(1)] };
        await Assert.That(Rows(Read(heif, Placed(heif), ct)!)).IsEqualTo("00 01\n10 11\n20 21");
    }

    [Test]
    public async Task A_File_With_The_Wide_Numbers_Of_A_Very_Large_One_Reads_The_Same(CancellationToken ct)
    {
        var heif = new TestHeif { Wide = true, LengthSize = 2 };
        await Assert.That(Rows(Read(heif, Placed(heif), ct)!)).IsEqualTo(Rows(Read(new TestHeif(), Placed(heif), ct)!));
    }

    [Test]
    public async Task Its_Parts_Are_Found_Wherever_The_File_Keeps_Them(CancellationToken ct)
    {
        var expected = Rows(Read(new TestHeif(), Placed(new TestHeif()), ct)!);
        // As an iPhone keeps the description of the tiles; each part in two pieces; and both.
        foreach (var heif in new[] { new TestHeif { Inside = true }, new TestHeif { InPieces = true }, new TestHeif { Inside = true, InPieces = true } })
        {
            var hevc = Placed(heif);
            await Assert.That(Rows(Read(heif, hevc, ct)!)).IsEqualTo(expected);
            await Assert.That(hevc.Asked[1].Picture).IsEquivalentTo(new byte[] { 0, 0, 0, 1, 1 }, CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task Tiles_Wholly_Outside_The_Photo_Are_Never_Decoded(CancellationToken ct)
    {
        var heif = new TestHeif { Size = (4, 3), Tile = (4, 2), Grid = (3, 4) };
        var hevc = new StandInHevc((image, _) => StandInHevc.Even(image.Width, image.Height, 5, 128, 128));
        await Assert.That(Read(heif, hevc, ct)!.Rgb.All(b => b == 5)).IsTrue();
        await Assert.That(hevc.Asked.Select(a => a.Picture[^1])).IsEquivalentTo(new byte[] { 0, 3 }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_Decoder_That_Works_In_Larger_Steps_Hands_Back_More_Than_Is_Used(CancellationToken ct)
    {
        var heif = new TestHeif { Size = (3, 3), Tile = (3, 3), Grid = (1, 1) };
        var hevc = new StandInHevc((_, _) => new HevcPicture(4, 4, [1, 2, 3, 99, 4, 5, 6, 99, 7, 8, 9, 99, 99, 99, 99, 99], [128, 128, 128, 128], [128, 128, 128, 128]));
        await Assert.That(Rows(Read(heif, hevc, ct)!)).IsEqualTo("01 02 03\n04 05 06\n07 08 09");
    }

    // The one colour of an even picture.
    private static (int, int, int) Colour(TestHeif heif, StandInHevc hevc, CancellationToken ct)
    {
        var rgb = Read(heif, hevc, ct)!.Rgb;
        return (rgb[0], rgb[1], rgb[2]);
    }

    [Test]
    public async Task Colours_Are_Read_By_The_Matrix_And_Range_The_File_Names_And_BT_601_In_Full_When_None(CancellationToken ct)
    {
        // The same numbers: BT.601 in full makes them red, and what the file names makes them otherwise.
        await Assert.That(Colour(new TestHeif(), StandInHevc.Of(76, 85, 255), ct)).IsEqualTo((254, 0, 0));
        await Assert.That(Colour(new TestHeif { Boxes = [TestHeif.Nclx(1, 13, 6)] }, StandInHevc.Of(76, 85, 255), ct)).IsEqualTo((254, 0, 0));
        await Assert.That(Colour(new TestHeif { Boxes = [TestHeif.Nclx(1, 13, 1)] }, StandInHevc.Of(76, 85, 255), ct)).IsEqualTo((255, 25, 0));
        await Assert.That(Colour(new TestHeif { Boxes = [TestHeif.Nclx(1, 13, 6, full: false)] }, StandInHevc.Of(235, 128, 128), ct)).IsEqualTo((255, 255, 255));
        // Said of its tiles alone, as cameras say it.
        await Assert.That(Colour(new TestHeif { TileBoxes = [TestHeif.Nclx(1, 13, 1)] }, StandInHevc.Of(76, 85, 255), ct)).IsEqualTo((255, 25, 0));
    }

    [Test]
    public async Task Primaries_Naming_Display_P3_Are_Turned_To_Standard_Colours_And_Any_Others_Left_As_Their_Numbers(CancellationToken ct)
    {
        // Red 200, green 100, blue 100, nearly: in Display P3 that is a redder red in standard colours, as Apple shows it.
        var hevc = StandInHevc.Of(130, 111, 178);
        await Assert.That(Colour(new TestHeif { Boxes = [TestHeif.Nclx(1, 13, 6)] }, hevc, ct)).IsEqualTo((200, 100, 100));
        foreach (var transfer in new[] { 1, 13, 2 })
        {
            var (red, green, blue) = Colour(new TestHeif { Boxes = [TestHeif.Nclx(12, transfer, 6)] }, hevc, ct);
            await Assert.That(red).IsBetween(214, 217);
            await Assert.That(green).IsBetween(93, 96);
            await Assert.That(blue).IsBetween(96, 99);
        }
        foreach (var other in new[] { 2, 9, 11 }) await Assert.That(Colour(new TestHeif { Boxes = [TestHeif.Nclx(other, 13, 6)] }, hevc, ct)).IsEqualTo((200, 100, 100));
    }

    [Test]
    public async Task A_Profile_Says_The_Colours_Whatever_Else_The_File_Names(CancellationToken ct)
    {
        var adobe = ColorProfiles.AdobeRGB1998.ToByteArray()!;
        byte[] expected = [200, 100, 100];
        await Assert.That(ColourConversion.From(adobe)!.TryConvert(expected, expected)).IsTrue();
        foreach (var boxes in new List<byte[]>[] { [TestHeif.Profile(adobe)], [TestHeif.Nclx(12, 13, 6), TestHeif.Profile(adobe)] })
            await Assert.That(Colour(new TestHeif { Boxes = boxes }, StandInHevc.Of(130, 111, 178), ct)).IsEqualTo((expected[0], expected[1], expected[2]));
    }

    [Test]
    public async Task What_Is_Beside_The_Photo_Is_Never_Read(CancellationToken ct)
    {
        foreach (var beside in new[] { "urn:com:apple:photo:2020:aux:hdrgainmap", "urn:mpeg:hevc:2015:auxid:2" })
        {
            var heif = new TestHeif { Beside = beside };
            var hevc = Placed(heif);
            await Assert.That(Rows(Read(heif, hevc, ct)!)).IsEqualTo(Rows(Read(new TestHeif(), Placed(heif), ct)!));
            await Assert.That(hevc.Asked.Count).IsEqualTo(2);
        }
    }

    /// <summary>A file to read, named in the test's title.</summary>
    /// <param name="Name">What is the matter with it.</param>
    /// <param name="File">The file.</param>
    public sealed record FileCase(string Name, byte[] File)
    {
        /// <inheritdoc />
        public override string ToString() => Name;
    }

    /// <summary>Good files the reader leaves to the system.</summary>
    public static IEnumerable<Func<FileCase>> Refused()
    {
        yield return () => new("one picture and no tiles", new TestHeif { Kind = "hvc1" }.Write());
        yield return () => new("a picture made of another", new TestHeif { Kind = "iden" }.Write());
        yield return () => new("tiles in another coding", new TestHeif { TileKind = "av01" }.Write());
        yield return () => new("tiles of ten bits", new TestHeif { Coding = (1, 10, 8) }.Write());
        yield return () => new("colours of ten bits", new TestHeif { Coding = (1, 8, 10) }.Write());
        yield return () => new("4:2:2 samples", new TestHeif { Coding = (2, 8, 8) }.Write());
        yield return () => new("a crop", new TestHeif { Boxes = [TestHeif.Box("clap", new byte[32])] }.Write());
        yield return () => new("something it must understand and does not", new TestHeif { Boxes = [TestHeif.Box("new!", [1])] }.Write());
        yield return () => new("tiles turned one by one", new TestHeif { TileBoxes = [TestHeif.Turned(1)] }.Write());
        yield return () => new("transparency", new TestHeif { Beside = "urn:mpeg:hevc:2015:auxid:1" }.Write());
        yield return () => new("transparency by its newer name", new TestHeif { Beside = "urn:mpeg:mpegB:cicp:systems:auxiliary:alpha" }.Write());
        yield return () => new("transparency, its name running to the box's end", new TestHeif { Beside = "urn:mpeg:hevc:2015:auxid:1", BesideEnds = false }.Write());
        yield return () => new("PQ", new TestHeif { Boxes = [TestHeif.Nclx(9, 16, 9)] }.Write());
        yield return () => new("HLG", new TestHeif { Boxes = [TestHeif.Nclx(9, 18, 9)] }.Write());
        yield return () => new("an unknown matrix", new TestHeif { Boxes = [TestHeif.Nclx(1, 13, 8)] }.Write());
        yield return () => new("an unusable profile", new TestHeif { Boxes = [TestHeif.Profile([1, 2, 3])] }.Write());
        yield return () => new("a grid in many colours, by its profile's other name", new TestHeif { Boxes = [TestHeif.Box("colr", "rICC"u8.ToArray(), [1, 2, 3])] }.Write());
        yield return () => new("a newer kind of grid", new TestHeif { Description = [1, 0, 0, 1, 0, 6, 0, 4] }.Write());
        yield return () => new("tiles kept within another item", new TestHeif { Method = 2 }.Write());
        yield return () => new("a picture that runs to the file's end", Patched(new TestHeif().Write(), "iloc", 18, 0, 0, 0, 0));
        yield return () => new("pictures that follow one another, as a film", [.. TestHeif.Box("ftyp", "msf1"u8.ToArray()), .. TestHeif.Box("moov", [1])]);
        yield return () => new("a description larger than any photo's", WithinMeta(new TestHeif().Write(), TestHeif.Box("free", new byte[16 << 20])));
    }

    [Test]
    [MethodDataSource(nameof(Refused))]
    public async Task What_It_Does_Not_Read_Is_Left_To_The_System_Before_Anything_Is_Decoded(FileCase file, CancellationToken ct)
    {
        var hevc = StandInHevc.Of(1, 2, 3);
        await Assert.That(new HeifReader(hevc).Read(file.File, ct)).IsNull();
        await Assert.That(hevc.Asked).IsEmpty();
    }

    [Test]
    public async Task A_Property_That_Need_Not_Be_Understood_Is_Passed_Over(CancellationToken ct)
        => await Assert.That(Read(new TestHeif { Boxes = [TestHeif.Box("new!", [1])], Essential = false }, StandInHevc.Of(1, 128, 128), ct)).IsNotNull();

    [Test]
    public async Task A_Picture_With_Colours_And_A_Grey_Profile_Is_Left_To_The_System(CancellationToken ct)
    {
        var heif = new TestHeif { Boxes = [TestHeif.Profile(TestProfiles.Holding([("kTRC", TestProfiles.Power(2.2))], colours: "GRAY"))] };
        await Assert.That(Read(heif, StandInHevc.Of(76, 85, 255), ct)).IsNull();
        await Assert.That(Read(heif, StandInHevc.Of(76, 128, 128), ct)).IsNotNull();
    }

    private static byte[] Patched(byte[] file, string box, int at, params byte[] with)
    {
        var place = file.AsSpan().IndexOf(System.Text.Encoding.ASCII.GetBytes(box)) + 4 + at;
        with.CopyTo(file, place);
        return file;
    }

    // The file with one more box in what describes its photo, before the rest of it.
    private static byte[] WithinMeta(byte[] file, byte[] box)
    {
        var pitm = file.AsSpan().IndexOf("pitm"u8) - 4;
        byte[] whole = [.. file[..pitm], .. box, .. file[pitm..]];
        var meta = whole.AsSpan().IndexOf("meta"u8) - 4;
        BinaryPrimitives.WriteInt32BigEndian(whole.AsSpan(meta), BinaryPrimitives.ReadInt32BigEndian(whole.AsSpan(meta)) + box.Length);
        return whole;
    }

    /// <summary>Files that are damaged, or made to do harm.</summary>
    public static IEnumerable<Func<FileCase>> Damaged()
    {
        var good = new TestHeif();
        yield return () => new("nothing but its first box", good.Write()[..24]);
        yield return () => new("no tiles tied to it", new TestHeif { Tied = 0 }.Write());
        yield return () => new("a tile too few", new TestHeif { Tied = 1 }.Write());
        yield return () => new("a tile too many", new TestHeif { Tied = 3 }.Write());
        yield return () => new("tiles that do not cover it", new TestHeif { Size = (9, 4) }.Write());
        yield return () => new("tiles that do not reach its foot", new TestHeif { Size = (6, 5) }.Write());
        yield return () => new("no width", new TestHeif { Size = (0, 4) }.Write());
        yield return () => new("no height", new TestHeif { Size = (6, 0) }.Write());
        yield return () => new("tiles of no width", new TestHeif { Tile = (0, 4) }.Write());
        yield return () => new("tiles of no height", new TestHeif { Tile = (4, 0) }.Write());
        yield return () => new("wider than any picture read", new TestHeif { Size = (DecodedPicture.MaxEdge + 1, 4), Tile = (DecodedPicture.MaxEdge, 4), Wide = true }.Write());
        yield return () => new("taller than any picture read", new TestHeif { Size = (6, DecodedPicture.MaxEdge + 1), Tile = (4, DecodedPicture.MaxEdge + 1), Wide = true }.Write());
        yield return () => new("tiles larger than any picture read", new TestHeif { Tile = (DecodedPicture.MaxEdge + 1, 4) }.Write());
        yield return () => new("tiles taller than any picture read", new TestHeif { Tile = (4, DecodedPicture.MaxEdge + 1) }.Write());
        yield return () => new("more pixels than memory holds", new TestHeif { Size = (32_000, 32_000), Tile = (16_000, 32_000), Wide = true }.Write());
        yield return () => new("a grid cut short", new TestHeif { Description = [0, 0, 0] }.Write());
        yield return () => new("a tile's part longer than the tile", new TestHeif { LengthSize = 1, Coded = _ => [] }.Write() is var f ? [.. f[..^1], 200] : []);
        yield return () => new("a box shorter than its own name", Patched(good.Write(), "pitm", -8, 0, 0, 0, 7));
        yield return () => new("a box longer than what holds it", Patched(good.Write(), "ipco", -8, 0x7F, 0, 0, 0));
        yield return () => new("a primary picture that is not there", Patched(good.Write(), "pitm", 4, 0, 77));
        yield return () => new("a property that is not there", Patched(good.Write(), "ipma", 11, 0x7F));
        yield return () => new("places of nine bytes", Patched(good.Write(), "iloc", 4, 0x94));
        yield return () => new("more places than the file has room for", Patched(good.Write(), "iloc", 12, 0xFF, 0xFF));
        yield return () => new("a place beyond the file", Patched(good.Write(), "iloc", 14, 0x7F, 0xFF, 0xFF, 0xFF));
        yield return () => new("a place past all numbers", Patched(new TestHeif { Wide = true }.Write(), "iloc", 28, 0xFF));
        // Each of these reads on into the box after it, over and over when a file is made of thousands of them.
        yield return () => new("a tie to more pictures than its box holds", Patched(new TestHeif { Beside = "gain" }.Write(), "auxl", 2, 0, 9));
        yield return () => new("properties of more items than their box holds", Patched(good.Write(), "ipma", 7, 4));
        yield return () => new("more parts to tell a decoder than their box holds", Patched(good.Write(), "hvcC", 22, 3));
        yield return () => new("more to tell a decoder than any photo has", new TestHeif { Told = new byte[0xFFFF] }.Write());
        yield return () => new("more items than the file has room for", Patched(new TestHeif { Wide = true }.Write(), "iinf", 4, 0x7F, 0xFF, 0xFF, 0xFF));
    }

    [Test]
    [MethodDataSource(nameof(Damaged))]
    public async Task A_Damaged_File_Can_Only_Be_Unreadable(FileCase file, CancellationToken ct)
    {
        var refused = await Assert.That(() => new HeifReader(StandInHevc.Of(1, 2, 3)).Read(file.File, ct)).ThrowsExactly<UnreadableImageException>();
        await Assert.That(refused!.Message).IsNotEmpty();
    }

    [Test]
    public async Task A_Tile_Of_Another_Size_Than_The_First_Is_Damage(CancellationToken ct)
    {
        // The second tile takes the photo's own size for its size.
        var file = new TestHeif().Write();
        var ipma = file.AsSpan().IndexOf("ipma"u8);
        // Its entries: the photo's one property, then two tiles with two each.
        var second = ipma + 4 + 4 + 4 + (2 + 1 + 1) + (2 + 1 + 2) + 2 + 1;
        await Assert.That(file[second]).IsEqualTo((byte)2);
        file[second] = 1;
        await Assert.That(() => new HeifReader(StandInHevc.Of(1, 2, 3)).Read(file, ct)).ThrowsExactly<UnreadableImageException>();
    }

    [Test]
    public async Task An_Item_Pieced_Together_From_More_Than_The_File_Holds_Is_Refused_Before_It_Fills_The_Memory(CancellationToken ct)
    {
        // The same bytes asked for thousands of times over, by an item that names its place that often.
        var file = new TestHeif().Write();
        var iloc = file.AsSpan().IndexOf("iloc"u8) + 4;
        var first = file.AsSpan(iloc + 14, 8).ToArray();
        BinaryPrimitives.WriteInt32BigEndian(first, 0);
        BinaryPrimitives.WriteInt32BigEndian(first.AsSpan(4), file.Length);
        var harmful = TestHeif.Box("iloc", [0, 0, 0, 0, 0x44, 0, 0, 1, 0, 1, 0, 0, 0xFF, 0xFF], [.. Enumerable.Repeat(first, 0xFFFF).SelectMany(p => p)]);
        // Put before the good one, whose box is then never looked at.
        var whole = WithinMeta(file, harmful);
        await Assert.That(() => new HeifReader(StandInHevc.Of(1, 2, 3)).Read(whole, ct)).ThrowsExactly<UnreadableImageException>();
    }

    // A photo of eight tiles that all name the first, whose coded picture is this long.
    private static byte[] OfOneTileOverAndOver(int length)
        => Patched(new TestHeif { Size = (32, 4), Grid = (8, 1), Coded = tile => new byte[tile == 0 ? length : 1] }.Write(), "dimg", 4, [.. Enumerable.Repeat((byte[])[0, 10], 8).SelectMany(id => id)]);

    [Test]
    public async Task A_Tile_Named_Over_And_Over_Is_Decoded_Only_While_That_Is_No_More_Than_The_File_Holds(CancellationToken ct)
    {
        var hevc = StandInHevc.Of(9, 128, 128);
        await Assert.That(new HeifReader(hevc).Read(OfOneTileOverAndOver(4), ct)).IsNotNull();
        await Assert.That(hevc.Asked.Count).IsEqualTo(8);
        await Assert.That(() => new HeifReader(hevc).Read(OfOneTileOverAndOver(1_000), ct)).ThrowsExactly<UnreadableImageException>();
        await Assert.That(hevc.Asked.Count).IsEqualTo(8);
    }

    [Test]
    [Arguments(68, 4)]
    [Arguments(4, 68)]
    public async Task Tiles_Far_Larger_Than_The_File_Says_Are_Given_Up_At_The_First(int width, int height, CancellationToken ct)
    {
        // A small photo could otherwise ask for thousands of enormous pictures.
        var hevc = new StandInHevc((_, _) => StandInHevc.Even(width, height, 1, 1, 1));
        await Assert.That(() => Read(new TestHeif(), hevc, ct)).ThrowsExactly<UnreadableImageException>();
        await Assert.That(hevc.Asked.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_File_Cut_Short_Or_Changed_Anywhere_Is_Read_Left_Or_Unreadable_And_Nothing_Else(CancellationToken ct)
    {
        var random = new Random(176);
        foreach (var good in new[] { new TestHeif { Boxes = [TestHeif.Nclx(12, 1, 6), TestHeif.Turned(3)], Beside = "gain" }.Write(), new TestHeif { Wide = true, Boxes = [TestHeif.Mirrored(1)] }.Write() })
        {
            for (var length = 0; length < good.Length; length++) Try(good[..length]);
            for (var i = 0; i < 20_000; i++)
            {
                var changed = good.ToArray();
                for (var n = random.Next(1, 4); n > 0; n--) changed[random.Next(changed.Length)] = (byte)random.Next(256);
                Try(changed);
            }
        }

        void Try(byte[] file)
        {
            ct.ThrowIfCancellationRequested();
            // A decoder that is asked for a size of the file's making, and has none of it.
            var hevc = new StandInHevc((image, _) => image is { Width: <= 64, Height: <= 64 } ? StandInHevc.Even(image.Width, image.Height, 9, 9, 9) : throw new UnreadableImageException("Too large for a test."));
            // Any other error ends the test.
            try { new HeifReader(hevc).Read(file, ct); }
            catch (UnreadableImageException) { }
        }
    }

    [Test]
    [Arguments(SystemPart.HevcVideoExtensions, "Install HEVC Video Extensions from the Microsoft Store to read photos from an iPhone.")]
    [Arguments(SystemPart.MediaFeaturePack, "Add the Media Feature Pack in Windows Settings, then install HEVC Video Extensions from the Microsoft Store, to read photos from an iPhone.")]
    public async Task A_Photo_Waits_Where_The_System_Has_No_Hevc_Decoder_And_Says_What_To_Install(SystemPart missing, string said, CancellationToken ct)
    {
        var none = StandInHevc.Of(1, 1, 1);
        none.Missing = missing;
        var waits = await Assert.That(() => Read(new TestHeif(), none, ct)).ThrowsExactly<WaitingPictureException>();
        await Assert.That((waits!.Reason, waits.Message)).IsEqualTo((WaitingReason.Hevc, said));
        await Assert.That(none.Asked).IsEmpty();
    }

    [Test]
    public async Task A_Damaged_Photo_Is_Unreadable_And_Never_Waits(CancellationToken ct)
    {
        // Cut short at every length, down to its last byte: no decoder would make it whole.
        var whole = new TestHeif().Write();
        for (var length = 0; length < whole.Length; length += 7)
        {
            var none = StandInHevc.Of(1, 1, 1);
            none.Missing = SystemPart.HevcVideoExtensions;
            var cut = whole[..length];
            await Assert.That(() => new HeifReader(none).Read(cut, ct)).ThrowsExactly<UnreadableImageException>();
        }
    }

    [Test]
    public async Task Looking_Through_A_Photo_That_Waits_Can_Be_Stopped(CancellationToken ct)
    {
        var none = StandInHevc.Of(1, 1, 1);
        none.Missing = SystemPart.HevcVideoExtensions;
        await Assert.That(() => new HeifReader(none).Read(new TestHeif().Write(), new CancellationToken(canceled: true))).Throws<OperationCanceledException>();
    }

    [Test]
    public async Task A_Decoder_That_Fails_Makes_The_Photo_Unreadable_In_Its_Own_Words(CancellationToken ct)
    {
        var failing = new StandInHevc((image, tile) => tile == 0 ? StandInHevc.Even(image.Width, image.Height, 1, 1, 1) : throw new UnreadableImageException("Install HEVC Video Extensions."));
        await Assert.That(() => Read(new TestHeif(), failing, ct)).ThrowsExactly<UnreadableImageException>().WithMessage("Install HEVC Video Extensions.");
    }

    [Test]
    public async Task A_Decoder_That_Hands_Back_Too_Little_Makes_The_Photo_Unreadable(CancellationToken ct)
    {
        // Smaller pictures than the file says, one way or the other, or fewer.
        await Assert.That(() => Read(new TestHeif(), new StandInHevc((_, _) => StandInHevc.Even(2, 4, 1, 1, 1)), ct)).ThrowsExactly<UnreadableImageException>();
        await Assert.That(() => Read(new TestHeif(), new StandInHevc((_, _) => StandInHevc.Even(4, 2, 1, 1, 1)), ct)).ThrowsExactly<UnreadableImageException>();
        await Assert.That(() => Read(new TestHeif(), new OfFewer(0), ct)).ThrowsExactly<UnreadableImageException>();
        await Assert.That(() => Read(new TestHeif(), new OfFewer(1), ct)).ThrowsExactly<UnreadableImageException>();
    }

    /// <summary>A decoder that hands back so many pictures and no more, whatever it is given.</summary>
    private sealed class OfFewer(int count) : IHevcDecoder
    {
        /// <inheritdoc />
        public IEnumerable<HevcPicture> Decode(IEnumerable<HevcImage> images, CancellationToken ct) => images.Take(count).Select(i => StandInHevc.Even(i.Width, i.Height, 1, 1, 1));
    }

    [Test]
    public async Task Colours_Said_In_A_Way_Not_Known_Are_As_If_None_Were(CancellationToken ct)
        => await Assert.That(Colour(new TestHeif { Boxes = [TestHeif.Box("colr", "nclc"u8.ToArray(), [0, 9])] }, StandInHevc.Of(76, 85, 255), ct)).IsEqualTo((254, 0, 0));

    [Test]
    public async Task Stopping_Is_Not_Taken_For_A_Photo_That_Cannot_Be_Read()
        => await Assert.That(() => Read(new TestHeif(), StandInHevc.Of(1, 2, 3), new CancellationToken(canceled: true))).Throws<OperationCanceledException>();

    [Test]
    public async Task A_Files_Colours_Can_Be_Asked_Of_One_That_Is_Not_Read()
    {
        var colour = HeifFile.Read(new TestHeif { Kind = "hvc1", Boxes = [TestHeif.Nclx(12, 1, 6, full: false)] }.Write()).Colour;
        await Assert.That((colour.Primaries, colour.Transfer, colour.Matrix, colour.IsFullRange, colour.Profile is null)).IsEqualTo((12, 1, 6, false, true));
        // Two is how the numbers themselves say that nothing is named.
        var none = HeifFile.Read(new TestHeif { Kind = "hvc1" }.Write()).Colour;
        await Assert.That((none.Primaries, none.Transfer, none.Matrix, none.IsFullRange, none.Profile is null)).IsEqualTo((2, 2, 2, true, true));
    }
}
