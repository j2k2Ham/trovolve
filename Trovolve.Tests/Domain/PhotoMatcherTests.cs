using Trovolve.Domain.Entities;
using Trovolve.Domain.Matching;
using Trovolve.Domain.ValueObjects;
using static Trovolve.Tests.TestPhotos;

namespace Trovolve.Tests.Domain;

/// <summary>Telling the same shot from a look-alike and from an unrelated picture.</summary>
public class PhotoMatcherTests
{
    [Test]
    public async Task Same_Instant_And_Near_Identical_Pixels_Is_The_Same_Picture(CancellationToken ct)
    {
        var original = Make("IMG_4198.HEIC", taken: Shot);
        var converted = Make("IMG_4198.JPG", taken: Shot, signature: Signature(0.13), format: "JPEG");
        var verdict = PhotoMatcher.Compare(original, converted);
        await Assert.That(verdict!.Kind).IsEqualTo(MatchKind.SamePicture);
        await Assert.That(verdict.HashDistance).IsEqualTo(0);
        await Assert.That(verdict.Difference).IsGreaterThanOrEqualTo(0.12).And.IsLessThanOrEqualTo(0.14);
    }

    [Test]
    public async Task Burst_Frames_Are_Only_Similar_However_Alike_They_Look(CancellationToken ct)
    {
        var first = Make("IMG_6527.JPG", taken: Shot);
        var next = Make("IMG_6528.JPG", taken: Shot.AddMilliseconds(54));
        await Assert.That(PhotoMatcher.Compare(first, next)!.Kind).IsEqualTo(MatchKind.Similar);
    }

    [Test]
    public async Task A_Millisecond_Of_Drift_In_The_Stamp_Is_Still_The_Same_Shot(CancellationToken ct)
    {
        var a = Make("IMG_E8975.HEIC", taken: Shot);
        var b = Make("IMG_E8975.JPG", taken: Shot.AddMilliseconds(1));
        await Assert.That(PhotoMatcher.Compare(a, b)!.Kind).IsEqualTo(MatchKind.SamePicture);
    }

    [Test]
    public async Task A_Copy_That_Lost_Its_Sub_Seconds_Matches_Within_The_Second(CancellationToken ct)
    {
        var original = Make("IMG_0001.HEIC", taken: Shot);
        var copy = Make("copy.jpg", taken: Shot.AddMilliseconds(-Shot.Millisecond));
        await Assert.That(PhotoMatcher.Compare(original, copy)!.Kind).IsEqualTo(MatchKind.SamePicture);
        await Assert.That(PhotoMatcher.Compare(copy, original)!.Kind).IsEqualTo(MatchKind.SamePicture);
        var laterShot = Make("later.jpg", taken: Shot.AddMilliseconds(-Shot.Millisecond).AddSeconds(3));
        await Assert.That(PhotoMatcher.Compare(original, laterShot)!.Kind).IsEqualTo(MatchKind.Similar);
    }

    [Test]
    public async Task An_Edited_Version_Is_Never_A_Duplicate_Of_Its_Original(CancellationToken ct)
    {
        var original = Make("IMG_8975.HEIC", taken: Shot);
        var edited = Make("IMG_E8975.HEIC", taken: Shot);
        await Assert.That(PhotoMatcher.Compare(original, edited)!.Kind).IsEqualTo(MatchKind.Similar);
        await Assert.That(PhotoMatcher.Compare(edited, original)!.Kind).IsEqualTo(MatchKind.Similar);
    }

    [Test]
    public async Task Two_Saves_Of_The_Same_Edit_Are_The_Same_Picture(CancellationToken ct)
    {
        var heic = Make("IMG_E8975.HEIC", taken: Shot);
        var jpeg = Make("IMG_E8975.JPG", taken: Shot, format: "JPEG");
        await Assert.That(PhotoMatcher.Compare(heic, jpeg)!.Kind).IsEqualTo(MatchKind.SamePicture);
    }

    [Test]
    [Arguments(0.1, MatchKind.SamePicture)]
    [Arguments(0.18, MatchKind.SamePicture)]
    [Arguments(0.21, MatchKind.Similar)]
    [Arguments(0.3, MatchKind.Similar)] // as close as burst frames get: not enough without a capture time
    public async Task Without_Capture_Times_Pixels_Must_Match_More_Closely(double difference, MatchKind expected, CancellationToken ct)
    {
        var a = Make("a.jpg");
        var b = Make("b.jpg", signature: Signature(difference));
        await Assert.That(PhotoMatcher.Compare(a, b)!.Kind).IsEqualTo(expected);
    }

    [Test]
    [Arguments(0.3, MatchKind.SamePicture)] // a resized copy that was stripped of its details when shared
    [Arguments(0.45, MatchKind.SamePicture)]
    [Arguments(0.52, MatchKind.Similar)]
    [Arguments(0.6, MatchKind.Similar)]
    public async Task A_Copy_Stripped_Of_Its_Capture_Time_Still_Matches_Its_Original(double difference, MatchKind expected, CancellationToken ct)
    {
        var original = Make("IMG_2122.JPG", taken: Shot, width: 3396, height: 1927);
        var shared = Make("SKOZ2556.JPG", signature: Signature(difference), width: 1600, height: 908);
        await Assert.That(PhotoMatcher.Compare(original, shared)!.Kind).IsEqualTo(expected);
    }

    [Test]
    public async Task Visibly_Different_Pixels_Are_Unrelated(CancellationToken ct)
    {
        var a = Make("a.jpg", taken: Shot);
        var b = Make("b.jpg", taken: Shot, signature: Signature(PhotoMatcher.SimilarDifference + 0.5));
        await Assert.That(PhotoMatcher.Compare(a, b)).IsNull();
    }

    [Test]
    public async Task Hashes_Are_Compared_Bit_By_Bit_Up_To_The_Candidate_Limit(CancellationToken ct)
    {
        var a = Make("a.jpg", hash: 0);
        var atLimit = Make("b.jpg", hash: (1UL << PhotoMatcher.CandidateBits) - 1);
        var beyond = Make("c.jpg", hash: (1UL << (PhotoMatcher.CandidateBits + 1)) - 1);
        await Assert.That(PhotoMatcher.Compare(a, atLimit)!.HashDistance).IsEqualTo(PhotoMatcher.CandidateBits);
        await Assert.That(PhotoMatcher.Compare(a, beyond)).IsNull();
        // The old comparison counted differing hex characters: 16 for this pair, which differs in all 64 bits.
        await Assert.That(PhotoMatcher.HashDistance(0x7777777777777777, 0x8888888888888888)).IsEqualTo(64);
    }

    [Test]
    public async Task A_Different_Shape_Is_Not_A_Copy(CancellationToken ct)
    {
        var full = Make("a.jpg", taken: Shot, width: 4032, height: 3024);
        var cropped = Make("b.jpg", taken: Shot, width: 3024, height: 3024);
        await Assert.That(PhotoMatcher.Compare(full, cropped)).IsNull();
        var resized = Make("c.jpg", taken: Shot, width: 1600, height: 1200);
        await Assert.That(PhotoMatcher.Compare(full, resized)).IsNotNull();
    }

    [Test]
    public async Task Photos_That_Were_Not_Decoded_Cannot_Be_Compared(CancellationToken ct)
    {
        var good = Make("a.jpg");
        var noSignature = Make("b.jpg"); noSignature.Signature = null;
        var noHash = Make("c.jpg"); noHash.PerceptualHash = null;
        var oldHash = Make("d.jpg"); oldHash.PerceptualHash = "FFFF";
        var noSize = Make("e.jpg", width: 0, height: 0);
        var noHeight = Make("g.jpg", height: 0);
        var otherLength = Make("f.jpg", signature: new byte[12]);
        var otherLengthToo = Make("h.jpg", signature: new byte[12]);
        await Assert.That(PhotoMatcher.Compare(good, noSignature)).IsNull();
        await Assert.That(PhotoMatcher.Compare(noHeight, good)).IsNull();
        await Assert.That(PhotoMatcher.Compare(noSignature, good)).IsNull();
        await Assert.That(PhotoMatcher.Compare(good, noHash)).IsNull();
        await Assert.That(PhotoMatcher.Compare(oldHash, good)).IsNull();
        await Assert.That(PhotoMatcher.Compare(good, noSize)).IsNull();
        await Assert.That(PhotoMatcher.Compare(noSize, good)).IsNull();
        await Assert.That(PhotoMatcher.Compare(good, otherLength)).IsNull();
        await Assert.That(PhotoMatcher.Compare(otherLength, otherLengthToo)).IsNull();
    }

    [Test]
    [Arguments("00000000000000FF", true)]
    [Arguments("ff00000000000000", true)]
    [Arguments("FFFF", false)]
    [Arguments("ZZZZZZZZZZZZZZZZ", false)]
    [Arguments(null, false)]
    public async Task Hash_Text_Must_Be_Sixteen_Hex_Characters(string? text, bool valid, CancellationToken ct)
        => await Assert.That(PhotoMatcher.TryParseHash(text, out _)).IsEqualTo(valid);

    [Test]
    [Arguments(0.3, MatchKind.SamePicture)]
    [Arguments(0.45, MatchKind.SamePicture)]
    [Arguments(0.52, MatchKind.Similar)]
    [Arguments(0.6, MatchKind.Similar)]
    public async Task Two_Files_Of_One_Instant_Are_One_Picture_Only_When_Their_Pixels_Agree(double difference, MatchKind expected, CancellationToken ct)
    {
        var a = Make("a.jpg", taken: Shot);
        var b = Make("b.jpg", taken: Shot, signature: Signature(difference));
        await Assert.That(PhotoMatcher.Compare(a, b)!.Kind).IsEqualTo(expected);
    }

    [Test]
    public async Task An_Even_Shift_Of_Colour_Leaves_A_Copy_A_Duplicate(CancellationToken ct)
    {
        // As a decoder that renders red and blue a little darker reads the same picture.
        var shifted = Colour((x, y) => (Scene(x, y) - 3, Scene(x, y), Scene(x, y) - 4));
        await Assert.That(PhotoMatcher.Compare(Make("IMG_1.HEIC", taken: Shot), Make("IMG_1.JPG", taken: Shot, signature: shifted))!.Kind).IsEqualTo(MatchKind.SamePicture);
        // With no capture times the pixels alone are enough too.
        await Assert.That(PhotoMatcher.Compare(Make("IMG_1.HEIC"), Make("IMG_1.JPG", signature: shifted))!.Kind).IsEqualTo(MatchKind.SamePicture);
    }

    [Test]
    public async Task A_Change_Of_Contrast_Leaves_A_Copy_A_Duplicate(CancellationToken ct)
    {
        var original = Make("IMG_1.HEIC", taken: Shot);
        var softer = Make("IMG_1.JPG", taken: Shot, signature: Grey((x, y) => 20 + 0.9 * Scene(x, y)));
        await Assert.That(PhotoMatcher.Compare(original, softer)!.Kind).IsEqualTo(MatchKind.SamePicture);
    }

    [Test]
    public async Task Burst_Frames_Stay_Similar_Through_A_Shift_Of_Brightness(CancellationToken ct)
    {
        var first = Make("IMG_6527.JPG", taken: Shot);
        var next = Make("IMG_6528.JPG", taken: Shot.AddMilliseconds(54), signature: Grey((x, y) => Scene(x, y) + 3));
        await Assert.That(PhotoMatcher.Compare(first, next)!.Kind).IsEqualTo(MatchKind.Similar);
    }

    [Test]
    public async Task Edges_In_Other_Places_Make_Two_Pictures_Unrelated_However_Close_Their_Brightness(CancellationToken ct)
    {
        var a = Make("a.jpg", taken: Shot);
        var b = Make("b.jpg", taken: Shot, signature: Signature(1.5));
        await Assert.That(PhotoMatcher.LumaDifference(a.Signature!, b.Signature!)).IsLessThan(PhotoMatcher.SimilarDifference);
        await Assert.That(PhotoMatcher.Compare(a, b)).IsNull();
        // Edges 1.93 apart, then 2.07: either side of the limit.
        await Assert.That(PhotoMatcher.Compare(a, Make("c.jpg", taken: Shot, signature: Signature(0.9)))!.Kind).IsEqualTo(MatchKind.Similar);
        await Assert.That(PhotoMatcher.Compare(a, Make("d.jpg", taken: Shot, signature: Signature(1)))).IsNull();
    }

    [Test]
    public async Task A_Picture_Relit_From_One_Side_Is_Still_Alike(CancellationToken ct)
    {
        // As an edit that lightens one side: the brightness moves by several levels, the edges stay where they were.
        var original = Make("a.jpg", taken: Shot);
        var relit = Make("b.jpg", taken: Shot, signature: Grey((x, y) => Scene(x, y) + x));
        var verdict = PhotoMatcher.Compare(original, relit);
        await Assert.That(verdict!.Kind).IsEqualTo(MatchKind.Similar);
        await Assert.That(verdict.Difference).IsGreaterThan(PhotoMatcher.SimilarDifference);
    }

    [Test]
    public async Task Pictures_With_No_Contrast_Are_Told_Apart_By_Their_Brightness(CancellationToken ct)
    {
        var grey = Make("a.png", signature: Grey((_, _) => 100));
        var again = Make("b.png", signature: Grey((_, _) => 100));
        var lighter = Make("c.png", signature: Grey((_, _) => 140));
        await Assert.That(PhotoMatcher.Compare(grey, again)!.Kind).IsEqualTo(MatchKind.SamePicture);
        await Assert.That(PhotoMatcher.Compare(grey, lighter)!.Kind).IsEqualTo(MatchKind.Similar);
        await Assert.That(PhotoMatcher.LumaDifference(grey.Signature!, lighter.Signature!)).IsEqualTo(40).Within(1e-9);
        // One flat, one not, either way round: the default picture's brightness is 116.5 on average.
        var shaded = Make("d.png");
        await Assert.That(PhotoMatcher.LumaDifference(grey.Signature!, shaded.Signature!)).IsEqualTo(16.5).Within(1e-9);
        await Assert.That(PhotoMatcher.LumaDifference(shaded.Signature!, grey.Signature!)).IsEqualTo(16.5).Within(1e-9);
    }

    [Test]
    public async Task Luma_Is_Compared_With_Each_Pictures_Brightness_And_Contrast_Taken_Out(CancellationToken ct)
    {
        // Dark on the left against dark at the top, each 100 on average and 50 either side: half the cells disagree by two
        // contrasts of 50, so 50 on average.
        var left = Grey((x, _) => x < 16 ? 50 : 150);
        var top = Grey((_, y) => y < 16 ? 50 : 150);
        await Assert.That(PhotoMatcher.LumaDifference(left, top)).IsEqualTo(50).Within(1e-9);
        // The same picture lighter and softer does not differ at all.
        await Assert.That(PhotoMatcher.LumaDifference(left, Grey((x, _) => x < 16 ? 120 : 160))).IsEqualTo(0).Within(1e-9);
        // Green counts most and blue least: 0.299, 0.587 and 0.114 of a flat picture's levels.
        var black = Grey((_, _) => 0);
        await Assert.That(PhotoMatcher.LumaDifference(black, Colour((_, _) => (100, 0, 0)))).IsEqualTo(29.9).Within(1e-9);
        await Assert.That(PhotoMatcher.LumaDifference(black, Colour((_, _) => (0, 100, 0)))).IsEqualTo(58.7).Within(1e-9);
        await Assert.That(PhotoMatcher.LumaDifference(black, Colour((_, _) => (0, 0, 100)))).IsEqualTo(11.4).Within(1e-9);
    }

    [Test]
    public async Task Edges_Are_Compared_Across_And_Down(CancellationToken ct)
    {
        // One edge of 100 in 32 of the 1,984 steps between neighbours; only its direction or its place differs.
        var across = Grey((x, _) => x < 16 ? 50 : 150);
        // Dark to light against light to dark: 4 x 61 x 100 / 62 squared.
        await Assert.That(PhotoMatcher.GradientDifference(across, Grey((x, _) => x < 16 ? 150 : 50))).IsEqualTo(6.347555).Within(1e-6);
        // Down instead of across, or in another column: 64 steps 100 apart, 6,400 over 1,984.
        await Assert.That(PhotoMatcher.GradientDifference(across, Grey((_, y) => y < 16 ? 50 : 150))).IsEqualTo(3.225806).Within(1e-6);
        await Assert.That(PhotoMatcher.GradientDifference(across, Grey((x, _) => x < 8 ? 50 : 150))).IsEqualTo(3.225806).Within(1e-6);
    }

    [Test]
    public async Task A_Black_And_White_Version_Of_A_Colour_Photo_Is_Only_Similar(CancellationToken ct)
    {
        // Red on one half and blue on the other, as bright as the grey picture everywhere.
        var colour = Colour((x, y) => x < 16 ? (Scene(x, y) + 20, Scene(x, y) - 10.2, Scene(x, y)) : (Scene(x, y), Scene(x, y) - 3.9, Scene(x, y) + 20));
        var original = Make("IMG_1.HEIC", taken: Shot, signature: colour);
        var grey = Make("IMG_1 bw.JPG", taken: Shot);
        await Assert.That(PhotoMatcher.LumaDifference(original.Signature!, grey.Signature!)).IsLessThan(PhotoMatcher.UnconfirmedSameDifference);
        await Assert.That(PhotoMatcher.Compare(original, grey)!.Kind).IsEqualTo(MatchKind.Similar);
        await Assert.That(PhotoMatcher.Compare(grey, original)!.Kind).IsEqualTo(MatchKind.Similar);
        // Two saves of either are still copies, as is one whose colour is only a little weaker.
        await Assert.That(PhotoMatcher.Compare(grey, Make("again.JPG", taken: Shot))!.Kind).IsEqualTo(MatchKind.SamePicture);
        var weaker = Colour((x, y) => x < 16 ? (Scene(x, y) + 18, Scene(x, y) - 9.2, Scene(x, y)) : (Scene(x, y), Scene(x, y) - 3.5, Scene(x, y) + 18));
        await Assert.That(PhotoMatcher.Compare(original, Make("IMG_1.JPG", taken: Shot, signature: weaker))!.Kind).IsEqualTo(MatchKind.SamePicture);
    }

    [Test]
    public async Task A_Trace_Of_Colour_In_A_Grey_Picture_Leaves_Its_Copy_A_Duplicate(CancellationToken ct)
    {
        // As a decoder's rounding leaves: one level of red in every other column.
        var traced = Colour((x, y) => (Scene(x, y) + x % 2, Scene(x, y), Scene(x, y)));
        await Assert.That(PhotoMatcher.Compare(Make("scan.png", taken: Shot), Make("scan.jpg", taken: Shot, signature: traced))!.Kind).IsEqualTo(MatchKind.SamePicture);
    }

    [Test]
    public async Task Nearly_Blank_Pictures_Are_Copies_Only_When_As_Bright_As_Each_Other(CancellationToken ct)
    {
        // The same faint noise on a dark frame and on a light one: with brightness taken out they do not differ at all.
        static byte[] Blank(double level) => Grey((x, y) => level + (x + y) % 2);
        var dark = Make("a.jpg", taken: Shot, signature: Blank(10));
        var light = Make("b.jpg", taken: Shot, signature: Blank(240));
        await Assert.That(PhotoMatcher.LumaDifference(dark.Signature!, light.Signature!)).IsEqualTo(0).Within(1e-9);
        await Assert.That(PhotoMatcher.Compare(dark, light)!.Kind).IsEqualTo(MatchKind.Similar);
        await Assert.That(PhotoMatcher.Compare(light, dark)!.Kind).IsEqualTo(MatchKind.Similar);
        // A level apart is within what two decoders make of one picture; two levels are not.
        await Assert.That(PhotoMatcher.Compare(dark, Make("c.jpg", taken: Shot, signature: Blank(11)))!.Kind).IsEqualTo(MatchKind.SamePicture);
        await Assert.That(PhotoMatcher.Compare(dark, Make("d.jpg", taken: Shot, signature: Blank(12)))!.Kind).IsEqualTo(MatchKind.Similar);
        // The same pattern faded almost to nothing is no copy of the picture it came from, either way round.
        var scene = Make("e.jpg", taken: Shot);
        var faded = Make("f.jpg", taken: Shot, signature: Grey((x, y) => 116.5 + (Scene(x, y) - 116.5) / 10));
        await Assert.That(PhotoMatcher.Compare(scene, faded)!.Kind).IsEqualTo(MatchKind.Similar);
        await Assert.That(PhotoMatcher.Compare(faded, scene)!.Kind).IsEqualTo(MatchKind.Similar);
    }

    [Test]
    [Arguments(0, 0.18, MatchKind.SamePicture)]
    [Arguments(0, 0.21, MatchKind.Similar)] // two frames of one second can look this alike
    [Arguments(1, 0, MatchKind.Similar)] // the next second's frame
    [Arguments(-1, 0, MatchKind.Similar)]
    public async Task Times_In_Whole_Seconds_Must_Be_Equal_And_The_Pixels_Closer(int seconds, double difference, MatchKind expected, CancellationToken ct)
    {
        var second = Shot.AddMilliseconds(-Shot.Millisecond);
        var a = Make("DSC_1.JPG", taken: second);
        var b = Make("DSC_2.JPG", taken: second.AddSeconds(seconds), signature: Signature(difference));
        await Assert.That(PhotoMatcher.Compare(a, b)!.Kind).IsEqualTo(expected);
    }

    [Test]
    [Arguments("ImageIO", 4, true)]
    [Arguments("WIC", 4, false)]        // another decoder
    [Arguments(null, 4, false)]         // a record from before decoders were named
    [Arguments("ImageIO", 3, false)]    // the same decoder, measured by an earlier version
    public async Task Pictures_Are_Compared_Only_When_Both_Were_Read_The_Same_Way(string? readBy, int version, bool compared)
    {
        var one = Make("a.HEIC", taken: Shot, readBy: "ImageIO", version: 4);
        var other = Make("a.JPG", taken: Shot, readBy: readBy, version: version);
        await Assert.That(PhotoMatcher.Compare(one, other) is not null).IsEqualTo(compared);
        await Assert.That(PhotoMatcher.Compare(other, one) is not null).IsEqualTo(compared);
    }

    // ---- a HEIC this device cannot read, and the JPEG made from it

    [Test]
    public async Task A_Jpeg_Is_Known_To_Be_Made_From_A_Heic_That_Waits_By_Their_Identifier_Or_Their_Moment(CancellationToken ct)
    {
        var (heic, jpeg) = Converted();
        await Assert.That(PhotoMatcher.IsMadeFrom(heic, jpeg)).IsTrue();
        // One identifier is enough, whatever became of the time.
        jpeg.TakenOn = null;
        await Assert.That(PhotoMatcher.IsMadeFrom(heic, jpeg)).IsTrue();

        // A panorama has no identifier: the moment stands for it, and only one known to a part of a second.
        var (panorama, itsJpeg) = Converted("IMG_0002", Details(id: null, customRendered: 6, editRecord: null));
        await Assert.That(PhotoMatcher.IsMadeFrom(panorama, itsJpeg)).IsTrue();
        itsJpeg.TakenOn = Shot.AddMilliseconds(1);
        await Assert.That(PhotoMatcher.IsMadeFrom(panorama, itsJpeg)).IsFalse();
        panorama.TakenOn = itsJpeg.TakenOn = Shot.AddMilliseconds(-Shot.Millisecond);
        await Assert.That(PhotoMatcher.IsMadeFrom(panorama, itsJpeg)).IsFalse();
        panorama.TakenOn = Shot;
        itsJpeg.TakenOn = null;
        await Assert.That(PhotoMatcher.IsMadeFrom(panorama, itsJpeg)).IsFalse();
        panorama.TakenOn = null;
        await Assert.That(PhotoMatcher.IsMadeFrom(panorama, itsJpeg)).IsFalse();
    }

    /// <summary>What an edit, or another capture, changes of a photo's details, one at a time.</summary>
    public static IEnumerable<Func<(string What, CaptureDetails? Changed)>> OtherDetails()
    {
        var details = Details(sceneFlags: 0, customRendered: 2);
        yield return () => ("another capture's identifier", details with { PhotoIdentifier = "9F00" });
        yield return () => ("an identifier lost", details with { PhotoIdentifier = null });
        yield return () => ("Apple's flags", details with { SceneFlags = 32 });
        yield return () => ("Apple's flags lost", details with { SceneFlags = null });
        yield return () => ("how it was made", details with { CustomRendered = 1 });
        yield return () => ("iOS 27's record", details with { EditRecord = "edited" });
        yield return () => ("iOS 27's record lost", details with { EditRecord = null });
        yield return () => ("its turn", details with { Orientation = 6 });
        yield return () => ("its width", details with { Width = 3024 });
        yield return () => ("its height", details with { Height = 4032 });
        yield return () => ("the program that saved it", details with { Software = "Photo Editor" });
        yield return () => ("all of them lost", null);
    }

    [Test]
    [MethodDataSource(nameof(OtherDetails))]
    public async Task A_Jpeg_Whose_Details_Say_Anything_Else_Is_Not_Taken_For_One_Made_From_It(string what, CaptureDetails? changed, CancellationToken ct)
    {
        var (heic, jpeg) = Converted(details: Details(sceneFlags: 0, customRendered: 2));
        await Assert.That(PhotoMatcher.IsMadeFrom(heic, jpeg)).IsTrue();
        jpeg.Details = changed;
        await Assert.That(PhotoMatcher.IsMadeFrom(heic, jpeg)).IsFalse().Because(what);
    }

    [Test]
    [Arguments(0, null, null, true)]
    [Arguments(null, 6, null, true)]
    [Arguments(null, null, "unedited", true)]
    [Arguments(null, null, null, false)] // an edit would look just like the photo it was made from
    public async Task A_Jpeg_Is_Matched_By_Its_Details_Only_Where_They_Would_Show_An_Edit(int? sceneFlags, int? customRendered, string? editRecord, bool matched, CancellationToken ct)
    {
        var (heic, jpeg) = Converted(details: Details(sceneFlags: sceneFlags, customRendered: customRendered, editRecord: editRecord));
        await Assert.That(PhotoMatcher.IsMadeFrom(heic, jpeg)).IsEqualTo(matched);
    }

    [Test]
    public async Task Only_A_Heic_That_Waits_And_A_Jpeg_Of_Its_Shape_Are_Matched_By_Their_Details(CancellationToken ct)
    {
        var (heic, jpeg) = Converted();
        // Read, its pixels decide; and nothing but a JPEG is made from it.
        var read = Make("IMG_0001.HEIC", taken: Shot);
        read.Details = heic.Details;
        await Assert.That(PhotoMatcher.IsMadeFrom(read, jpeg)).IsFalse();
        await Assert.That(PhotoMatcher.IsMadeFrom(heic, read)).IsFalse();
        // Cropped by a program that left the details as they were.
        var cropped = Make("IMG_0001 crop.JPG", taken: Shot, format: "JPEG", width: 3000, height: 3000);
        cropped.Details = heic.Details;
        await Assert.That(PhotoMatcher.IsMadeFrom(heic, cropped)).IsFalse();
        // An edited version by its name, whatever its details say; its own JPEG is a copy of it.
        var edited = Make("IMG_E0001.JPG", taken: Shot, format: "JPEG");
        edited.Details = heic.Details;
        await Assert.That(PhotoMatcher.IsMadeFrom(heic, edited)).IsFalse();
        await Assert.That(PhotoMatcher.IsMadeFrom(heic.MovedTo(Path.Combine("photos", "IMG_E0001.HEIC")), edited)).IsTrue();
        // Made smaller by a program that left the details as they were: the JPEG is then the better of the two.
        (heic.Width, heic.Height) = (jpeg.Width / 2, jpeg.Height / 2);
        await Assert.That(PhotoMatcher.IsMadeFrom(heic, jpeg)).IsFalse();
        (heic.Width, heic.Height, jpeg.Width, jpeg.Height) = (jpeg.Width, jpeg.Height, heic.Width, heic.Height);
        await Assert.That(PhotoMatcher.IsMadeFrom(heic, jpeg)).IsTrue();
        // One whose file does not say how large it is.
        heic.Width = heic.Height = 0;
        await Assert.That(PhotoMatcher.IsMadeFrom(heic, jpeg)).IsFalse();
        // An HDR photo, whose ordinary copy is matched by its pixels alone.
        var (hdr, ordinary) = Converted("IMG_0004");
        hdr.IsHdr = true;
        await Assert.That(PhotoMatcher.IsMadeFrom(hdr, ordinary)).IsFalse();
        // Two from anything but an iPhone, which say nothing of themselves.
        var (camera, itsJpeg) = Converted("DSC_0001");
        camera.Details = itsJpeg.Details = null;
        await Assert.That(PhotoMatcher.IsMadeFrom(camera, itsJpeg)).IsFalse();
    }
}
