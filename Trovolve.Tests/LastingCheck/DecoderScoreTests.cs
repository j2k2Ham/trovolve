using Trovolve.Domain.Imaging;
using Trovolve.Domain.Matching;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Tests.LastingCheck;

/// <summary>
/// The lasting check's bars (docs/adr/0003), on readings made up here: what breaks one, what is let through and
/// reported, and what is only reported. These need no stand-in set.
/// </summary>
public class DecoderScoreTests
{
    private const int Edge = ImageFingerprint.SignatureEdge;
    private static readonly DateTime Shot = TestPhotos.Shot;

    // A grey picture of smooth waves, with a chequer over it of so many levels each way. The matcher's luma measure comes
    // out close to that many levels, and its gradient measure close to twice as many.
    private static byte[] Waves(double chequer = 0)
    {
        var rgb = new byte[Edge * Edge * 3];
        for (var y = 0; y < Edge; y++)
            for (var x = 0; x < Edge; x++)
            {
                var level = 128 + 50 * Math.Sin(x / 5.0) + 40 * Math.Cos(y / 7.0) + ((x + y) % 2 == 0 ? chequer : -chequer);
                rgb.AsSpan((y * Edge + x) * 3, 3).Fill((byte)Math.Round(level));
            }
        return rgb;
    }

    private static Reading Read(byte[] signature, double sharpness = 500) => new(4000, 3000, 0xF0F0F0F0F0F0F0F0, signature, sharpness);

    private static StandInPicture Picture(string file, Reading magick, DateTime? taken = null, PictureFormat format = PictureFormat.Jpeg)
        => new(file, "", format, taken, magick);

    // The signature nearest the waves whose luma measure from them is the one asked for.
    private static byte[] Apart(double luma)
    {
        var waves = Waves();
        var moved = waves.ToArray();
        // One cell in so many a level lighter or darker in turn moves the measure in small, even steps.
        for (var i = 0; PhotoMatcher.LumaDifference(waves, moved) < luma; i++)
        {
            var cell = i * 37 % (Edge * Edge) * 3;
            for (var k = 0; k < 3; k++) moved[cell + k] = (byte)(moved[cell + k] + (i % 2 == 0 ? 1 : -1));
        }
        return moved;
    }

    private static DecoderScore Score(IReadOnlyList<StandInPicture> pictures, params Reading[] readings)
        => DecoderScore.Of("A decoder", pictures, pictures.Zip(readings).ToDictionary(p => p.First.File, p => p.Second), new Dictionary<string, string>());

    [Test]
    public async Task A_Decoder_That_Reads_Every_Picture_As_Magick_Does_Breaks_Nothing()
    {
        var score = Score([Picture("originals/IMG_1.JPG", Read(Waves())), Picture("originals/IMG_2.JPG", Read(Waves(3)))], Read(Waves()), Read(Waves(3)));
        await Assert.That(score.Broken).IsEmpty();
        await Assert.That(score.Report).Contains("Breaks no bar");
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Another_Verdict_Than_Magicks_Breaks_The_Bar_Whichever_Way_It_Goes(bool lost)
    {
        // One capture time, so that 0.5 is the limit: 0.3 apart is a duplicate, 0.7 a similar shot.
        var (magick, decoder) = lost ? (0.3, 0.7) : (0.7, 0.3);
        var score = Score([Picture("originals/IMG_1.JPG", Read(Waves()), Shot), Picture("originals/IMG_2.JPG", Read(Apart(magick)), Shot)],
            Read(Waves()), Read(Apart(decoder)));
        await Assert.That(score.Broken.Count).IsEqualTo(1);
        await Assert.That(score.Broken[0]).Contains("originals/IMG_1.JPG").And.Contains("originals/IMG_2.JPG")
            .And.Contains(lost ? "Magick.NET duplicate" : "Magick.NET similar").And.Contains(lost ? "A decoder similar" : "A decoder duplicate");
    }

    // So many pictures that match nothing, to make enough pairs for one in a thousand to mean something.
    private static IEnumerable<StandInPicture> Unrelated(int count)
        => Enumerable.Range(0, count).Select(i => Picture($"originals/IMG_{100 + i}.JPG", Read(Waves()) with { Hash = (ulong)(i + 1) * 0x9E3779B97F4A7C15 }));

    [Test]
    // Neither has a capture time, so the limit is 0.2 and its margin 0.004; with one it is 0.5 and 0.01.
    [Arguments(false, 0.198, true)]
    [Arguments(false, 0.190, false)]
    [Arguments(true, 0.495, true)]
    [Arguments(true, 0.480, false)]
    // Near the limit that is not the pair's own.
    [Arguments(true, 0.201, false)]
    public async Task A_Pair_Within_Two_Percent_Of_Its_Limit_May_Differ_And_Is_Reported(bool timed, double magick, bool allowed)
    {
        StandInPicture[] pictures = [Picture("originals/IMG_1.JPG", Read(Waves()), timed ? Shot : null), Picture("originals/IMG_2.JPG", Read(Apart(magick)), timed ? Shot : null), .. Unrelated(50)];
        var score = Score(pictures, [Read(Waves()), Read(Apart(0.7)), .. pictures[2..].Select(p => p.Magick)]);
        await Assert.That(score.Broken.Count).IsEqualTo(allowed ? 0 : 1);
        await Assert.That(score.Allowed.Count).IsEqualTo(allowed ? 1 : 0);
        if (allowed) await Assert.That(score.Report).Contains(score.Allowed[0]).And.Contains("within 2% of a limit");
    }

    [Test]
    public async Task More_Than_One_Pair_In_A_Thousand_At_A_Limit_Breaks_The_Bar()
    {
        var score = Score([Picture("originals/IMG_1.JPG", Read(Waves())), Picture("originals/IMG_2.JPG", Read(Apart(0.198)))], Read(Waves()), Read(Apart(0.3)));
        await Assert.That(score.Allowed.Count).IsEqualTo(1);
        await Assert.That(score.Broken.Count).IsEqualTo(1);
        await Assert.That(score.Broken[0]).Contains("1 in 1,000");
    }

    [Test]
    public async Task Only_The_Limit_That_Decided_A_Verdict_Excuses_Another()
    {
        // At the duplicates' limit by its luma, but lost altogether by its edges, whose limit is nowhere near.
        var score = Score([Picture("originals/IMG_1.JPG", Read(Waves()), Shot), Picture("originals/IMG_2.JPG", Read(Apart(0.495)), Shot)], Read(Waves()), Read(Waves(4)));
        await Assert.That(score.Broken.Count).IsEqualTo(1);
        await Assert.That(score.Broken[0]).Contains("Magick.NET duplicate").And.Contains("A decoder unrelated");
        await Assert.That(score.Allowed).IsEmpty();
    }

    [Test]
    // A JPEG read in hardware against a lossless copy: a duplicate may be lost to a similar shot, never the reverse.
    [Arguments(PictureFormat.Bmp, 0.15, 0.3, true)]
    [Arguments(PictureFormat.Bmp, 0.3, 0.15, false)]
    // Two JPEGs are read alike, so nothing excuses them.
    [Arguments(PictureFormat.Jpeg, 0.15, 0.3, false)]
    // Nor a HEIC, which a real Mac reads in hardware as well.
    [Arguments(PictureFormat.Heic, 0.15, 0.3, false)]
    public async Task Hardware_Against_Software_May_Lose_A_Duplicate_But_Never_Make_One(PictureFormat other, double magick, double decoder, bool allowed)
    {
        StandInPicture[] pictures = [Picture("made/IMG_1.jpg", Read(Waves())), Picture("other/IMG_2.x", Read(Apart(magick)), format: other)];
        var readings = new Dictionary<string, Reading> { [pictures[0].File] = Read(Waves()), [pictures[1].File] = Read(Apart(decoder)) };
        var score = DecoderScore.Of("ImageIO", pictures, readings, new Dictionary<string, string>(), jpegInHardware: true);
        await Assert.That(score.Broken.Count).IsEqualTo(allowed ? 0 : 1);
        await Assert.That(score.Allowed.Count).IsEqualTo(allowed ? 1 : 0);

        // Read in software alone, the same readings break the bar.
        await Assert.That(DecoderScore.Of("ImageIO", pictures, readings, new Dictionary<string, string>()).Broken.Count).IsEqualTo(1);
    }

    [Test]
    // A virtual Mac reads a JPEG in hardware and a HEIC in software, so there a duplicate may be lost, never made.
    [Arguments(PictureFormat.Heic, PictureFormat.Jpeg, 0.15, 0.3, true)]
    [Arguments(PictureFormat.Jpeg, PictureFormat.Heic, 0.15, 0.3, true)]
    [Arguments(PictureFormat.Heic, PictureFormat.Jpeg, 0.3, 0.15, false)]
    // Nor may it be lost altogether, to no match at all.
    [Arguments(PictureFormat.Heic, PictureFormat.Jpeg, 0.15, 4, false)]
    // Two pictures it reads in one way have nothing between them to excuse.
    [Arguments(PictureFormat.Heic, PictureFormat.Heic, 0.15, 0.3, false)]
    [Arguments(PictureFormat.Heic, PictureFormat.Bmp, 0.15, 0.3, false)]
    public async Task A_Virtual_Mac_May_Lose_A_Duplicate_Between_A_Jpeg_And_A_Heic(PictureFormat one, PictureFormat other, double magick, double decoder, bool allowed)
    {
        StandInPicture[] pictures = [Picture("nclx/1-13-6/IMG_1.x", Read(Waves()), format: one), Picture("iphone-jpeg/IMG_2.x", Read(Apart(magick)), format: other)];
        var readings = new Dictionary<string, Reading> { [pictures[0].File] = Read(Waves()), [pictures[1].File] = Read(decoder < 1 ? Apart(decoder) : Waves(decoder)) };
        var score = DecoderScore.Of("ImageIO", pictures, readings, new Dictionary<string, string>(), jpegInHardware: true, heicInSoftware: true);
        await Assert.That(score.Broken.Count).IsEqualTo(allowed ? 0 : 1);
        await Assert.That(score.Allowed.Count).IsEqualTo(allowed ? 1 : 0);
        if (allowed) await Assert.That(score.Report).Contains(score.Allowed[0]).And.Contains("one read in hardware and one in software");

        // A real Mac reads both in hardware, so the same readings break the bar there.
        await Assert.That(DecoderScore.Of("ImageIO", pictures, readings, new Dictionary<string, string>(), jpegInHardware: true).Broken.Count).IsEqualTo(1);
    }

    [Test]
    // Two copies of one capture, one in a profile built on tables: calling them duplicates is true.
    [Arguments("other/profiles/IMG_1.lut-perceptual.jpg", "other/profiles/IMG_1.prophoto.jpg", 0.65, 0.48, true)]
    [Arguments("originals/IMG_1.HEIC", "other/sharing/IMG_1.wcs-ios.jpg", 0.65, 0.48, true)]
    // A duplicate lost is still a duplicate lost.
    [Arguments("other/profiles/IMG_1.lut-perceptual.jpg", "other/profiles/IMG_1.prophoto.jpg", 0.3, 0.65, false)]
    // Never two captures, whose photo could then be deleted in bulk.
    [Arguments("other/profiles/IMG_1.lut-perceptual.jpg", "other/profiles/IMG_2.prophoto.jpg", 0.65, 0.48, false)]
    // Nor copies in profiles every decoder converts alike.
    [Arguments("other/profiles/IMG_1.adobe.jpg", "other/profiles/IMG_1.prophoto.jpg", 0.65, 0.48, false)]
    public async Task A_System_Converting_A_Table_Profile_May_Find_One_Captures_Copies_Duplicates(string one, string other, double magick, double decoder, bool allowed)
    {
        StandInPicture[] pictures = [Picture(one, Read(Waves()), Shot), Picture(other, Read(Apart(magick)), Shot)];
        var readings = new Dictionary<string, Reading> { [one] = Read(Waves()), [other] = Read(Apart(decoder)) };
        // Over 0.40 through Magick.NET too, so the bar for one capture says nothing of the pairs let through.
        var score = DecoderScore.Of("ImageIO", pictures, readings, new Dictionary<string, string>(), systemConvertsTables: true);
        await Assert.That(score.Allowed.Count).IsEqualTo(allowed ? 1 : 0);
        await Assert.That(score.Broken.Any(b => b.Contains("Magick.NET"))).IsEqualTo(!allowed);
        if (allowed) await Assert.That(score.Report).Contains(score.Allowed[0]).And.Contains("a profile built on tables");

        // Where Trovolve converts such a profile itself, as on Windows, the same readings break the bar (issue 88).
        await Assert.That(DecoderScore.Of("WIC", pictures, readings, new Dictionary<string, string>()).Allowed).IsEmpty();
    }

    [Test]
    // The capture saved twice, 0.45 apart: still a duplicate, but further than 0.40.
    [Arguments("originals/IMG_1.HEIC", "iphone-jpeg/IMG_1.JPEG", 0.1, 1)]
    // Two captures may lie as far apart as they do.
    [Arguments("originals/IMG_1.HEIC", "iphone-jpeg/IMG_2.JPEG", 0.1, 0)]
    // Magick.NET itself puts the copy that far.
    [Arguments("originals/IMG_1.HEIC", "other/profiles/IMG_1.lut.jpg", 0.42, 0)]
    public async Task One_Capture_Saved_Twice_Stays_Within_Its_Bar(string one, string other, double magick, int broken)
    {
        var score = Score([Picture(one, Read(Waves()), Shot), Picture(other, Read(Apart(magick)), Shot)], Read(Waves()), Read(Apart(0.45)));
        await Assert.That(score.Broken.Count).IsEqualTo(broken);
        if (broken > 0) await Assert.That(score.Broken[0]).Contains("over 0.40");
    }

    [Test]
    [Arguments(455, 0)]
    [Arguments(545, 0)]
    [Arguments(440, 1)]
    [Arguments(560, 1)]
    public async Task Sharpness_Stays_Within_A_Tenth_Of_Magicks(double sharpness, int broken)
    {
        var score = Score([Picture("originals/IMG_1.JPG", Read(Waves()))], Read(Waves(), sharpness));
        await Assert.That(score.Broken.Count).IsEqualTo(broken);
    }

    [Test]
    [Arguments(4000, 3000, 0)]
    [Arguments(3998, 3000, 1)]
    [Arguments(4000, 3001, 1)]
    public async Task Every_Picture_Is_As_Large_As_Magick_Reads_It(int width, int height, int broken)
    {
        var picture = Picture("originals/IMG_1.JPG", Read(Waves()));
        await Assert.That(Score([picture], Read(Waves()) with { Width = width, Height = height }).Broken.Count).IsEqualTo(broken);
    }

    [Test]
    public async Task How_Far_A_File_Reads_From_Magick_Is_Reported_And_Breaks_Nothing()
    {
        var score = Score([Picture("originals/IMG_1.JPG", Read(Waves()))], Read(Apart(1.5)));
        await Assert.That(score.Broken).IsEmpty();
        await Assert.That(score.Report).Contains("| JPEG | 1 | 1.50");
    }

    [Test]
    public async Task A_Picture_That_Cannot_Be_Read_Breaks_The_Bar_Unless_The_System_Lacks_Its_Extension()
    {
        StandInPicture[] pictures = [Picture("originals/IMG_1.HEIC", Read(Waves()), format: PictureFormat.Heic), Picture("originals/IMG_2.JPG", Read(Waves()))];
        var score = DecoderScore.Of("WIC", pictures, new Dictionary<string, Reading>(), new Dictionary<string, string>
        {
            ["originals/IMG_1.HEIC"] = "Install HEVC Video Extensions from the Microsoft Store to read photos from an iPhone.",
            ["originals/IMG_2.JPG"] = "The picture could not be decoded.",
        });
        await Assert.That(score.Skipped).IsEquivalentTo([PictureFormat.Heic]);
        await Assert.That(score.Report).Contains("1 HEIC picture skipped: Install HEVC Video Extensions");
        await Assert.That(score.Broken.Count).IsEqualTo(1);
        await Assert.That(score.Broken[0]).Contains("originals/IMG_2.JPG").And.Contains("The picture could not be decoded.");
    }

    [Test]
    public async Task An_Hdr_Picture_Is_Compared_With_Nothing_As_Magick_Reads_It_Without_Its_Light()
    {
        StandInPicture[] pictures = [Picture("originals/IMG_1.HEIC", Read(Waves()), Shot, PictureFormat.Heic), Picture("other/cameras/IMG_1.g422pq-t.heic", Read(Waves(4)), Shot, PictureFormat.Heic)];
        var score = Score(pictures, Read(Waves()), Read(Waves(), sharpness: 50));
        await Assert.That(score.Broken).IsEmpty();
        await Assert.That(score.Report).Contains("2 pictures of the stand-in set read, 0 pairs compared");
        // But it has to be read, where the system reads them.
        score = DecoderScore.Of("ImageIO", pictures, new Dictionary<string, Reading> { [pictures[0].File] = Read(Waves()) },
            new Dictionary<string, string> { [pictures[1].File] = HeifReader.HdrIsNotRead });
        await Assert.That(score.Broken.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Where_Trovolve_Does_Not_Read_Hdr_Yet_It_Has_To_Say_So_Of_Every_One()
    {
        StandInPicture[] pictures = [Picture("other/cameras/IMG_1.g422pq-t.heic", Read(Waves()), format: PictureFormat.Heic), Picture("other/cameras/IMG_1.g422hlg-t.heic", Read(Waves()), format: PictureFormat.Heic),
            Picture("other/cameras/IMG_1.g422s.heic", Read(Waves()), format: PictureFormat.Heic)];
        var score = Of(new() { [pictures[2].File] = Read(Waves()) }, new() { [pictures[0].File] = HeifReader.HdrIsNotRead, [pictures[1].File] = HeifReader.HdrIsNotRead });
        await Assert.That(score.Broken).IsEmpty();
        await Assert.That(score.Report).Contains("2 HDR pictures not read, as is meant for now");
        // Read as an ordinary one, not read for another reason, or an ordinary one taken for HDR.
        score = Of(new() { [pictures[0].File] = Read(Waves()) }, new() { [pictures[1].File] = "It is damaged.", [pictures[2].File] = HeifReader.HdrIsNotRead });
        await Assert.That(score.Broken.Count).IsEqualTo(3);
        foreach (var picture in pictures) await Assert.That(score.Broken.Count(b => b.Contains(picture.File, StringComparison.Ordinal))).IsEqualTo(1);

        DecoderScore Of(Dictionary<string, Reading> readings, Dictionary<string, string> unread) => DecoderScore.Of("Windows", pictures, readings, unread, readsHdr: false);
    }

    [Test]
    public async Task Pictures_Read_In_Two_Ways_Are_Never_Compared_As_The_Program_Never_Does()
    {
        StandInPicture[] pictures = [Picture("originals/IMG_1.JPG", Read(Waves()), Shot), Picture("originals/IMG_2.JPG", Read(Waves()), Shot)];
        var score = Score(pictures, Read(Waves()) with { ReadBy = "one" }, Read(Waves(4)) with { ReadBy = "another" });
        await Assert.That(score.Broken).IsEmpty();
        await Assert.That(score.Report).Contains("0 pairs compared");
        score = Score(pictures, Read(Waves()) with { ReadBy = "one" }, Read(Waves(4)) with { ReadBy = "one" });
        await Assert.That(score.Broken.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_File_The_System_Takes_Another_Picture_Of_Need_Only_Be_Read()
    {
        StandInPicture[] pictures = [Picture("other/samples/a.heic", Read(Waves())), Picture("other/samples/b.heic", Read(Waves()))];
        var readings = pictures.ToDictionary(p => p.File, p => Read(p == pictures[0] ? Waves() : Waves(4), sharpness: p == pictures[0] ? 500 : 5000));
        await Assert.That(DecoderScore.Of("ImageIO", pictures, readings, new Dictionary<string, string>()).Broken).IsNotEmpty();
        await Assert.That(DecoderScore.Of("ImageIO", pictures, readings, new Dictionary<string, string>(), onlyRead: new HashSet<string> { "other/samples/b.heic" }).Broken).IsEmpty();
    }
}
