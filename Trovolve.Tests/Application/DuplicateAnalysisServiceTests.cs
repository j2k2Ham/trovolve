using Moq;
using Trovolve.Application.Scanning.Services;
using Trovolve.Domain.Configuration;
using Trovolve.Domain.Matching;
using Trovolve.Domain.Entities;
using Trovolve.Domain.Repositories;
using Trovolve.Infrastructure.Persistence;
using static Trovolve.Tests.TestPhotos;

namespace Trovolve.Tests.Application;

/// <summary>Grouping the photos scans recorded into copies and look-alikes, around the best of each.</summary>
public class DuplicateAnalysisServiceTests
{
    private static readonly PhotoRanking KeepJpeg = new(FormatPreference.WidelyCompatible);

    // Hashes far enough apart that the pictures are never compared.
    private const ulong PictureA = 0x0000000000000000, PictureB = 0xFFFFFFFF00000000, PictureC = 0x00000000FFFFFFFF;

    [Test]
    public async Task Pictures_With_The_Same_Hash_But_Another_Shape_Are_Not_Grouped(CancellationToken ct)
    {
        // Close enough by hash to be compared, and then told apart: one is upright, the other on its side.
        var analysis = DuplicateAnalysisService.Analyze([Make("landscape.jpg"), Make("portrait.jpg", width: 3024, height: 4032)], ct: ct);
        await Assert.That(analysis.Duplicates).IsEmpty();
        await Assert.That(analysis.Similar).IsEmpty();
    }

    [Test]
    public async Task A_Lone_Photo_Is_Not_A_Duplicate_Of_Anything(CancellationToken ct)
    {
        var analysis = DuplicateAnalysisService.Analyze([Make("only.jpg")], ct: ct);
        await Assert.That(analysis.Duplicates).IsEmpty();
        await Assert.That(analysis.Similar).IsEmpty();
    }

    [Test]
    public async Task Identical_Files_Form_A_Group_Around_The_Plainest_Copy(CancellationToken ct)
    {
        var copy = Make("IMG_2736a.JPG", contentHash: "SAME", size: 500);
        var plain = Make("IMG_2736.JPG", contentHash: "same", size: 500);
        var other = Make("other.jpg", hash: PictureB);
        var group = DuplicateAnalysisService.Analyze([copy, other, plain], ct: ct).Duplicates.Single();
        await Assert.That(group.Keeper).IsSameReferenceAs(plain);
        var member = group.Members.Single();
        await Assert.That(member.Photo).IsSameReferenceAs(copy);
        await Assert.That(member.Match).IsEqualTo(MatchKind.Identical);
        await Assert.That(group.ReclaimableBytes).IsEqualTo(500);
        await Assert.That(group.Key).IsEqualTo(plain.Id.ToString());
    }

    [Test]
    public async Task Pictures_Read_Two_Ways_Are_Matched_By_Their_Bytes_Alone(CancellationToken ct)
    {
        // One picture four times: a HEIC and its JPEG as an earlier version read them, and the JPEG's copy and another
        // format of it as this one did. By pixels alone, all four are the same.
        var heic = Make("a.HEIC", taken: Shot, version: 3);
        var jpeg = Make("a.JPG", contentHash: "J", taken: Shot, format: "JPEG", version: 3);
        var copy = Make("a (1).JPG", contentHash: "J", taken: Shot, format: "JPEG", readBy: "Windows", version: 4);
        var tiff = Make("a.TIF", taken: Shot, readBy: "Windows", version: 4);

        // The earlier results stand among themselves.
        var earlier = DuplicateAnalysisService.Analyze([heic, jpeg], ct: ct).Duplicates.Single();
        await Assert.That(earlier.Members.Single().Match).IsEqualTo(MatchKind.SamePicture);
        // Read two ways, only the bytes tell.
        await Assert.That(DuplicateAnalysisService.Analyze([heic, tiff], ct: ct).Duplicates).IsEmpty();
        await Assert.That(DuplicateAnalysisService.Analyze([heic, tiff], ct: ct).Similar).IsEmpty();
        await Assert.That(DuplicateAnalysisService.Analyze([jpeg, copy], ct: ct).Duplicates.Single().Members.Single().Match).IsEqualTo(MatchKind.Identical);
    }

    [Test]
    public async Task The_Other_Format_And_An_Identical_Twin_Join_The_Kept_Jpeg(CancellationToken ct)
    {
        var heic = Make("IMG_4198.HEIC", taken: Shot, size: 3_000);
        var jpeg = Make("IMG_4198.JPG", contentHash: "J", taken: Shot, format: "JPEG", quality: 94, size: 6_000, signature: Signature(0.1));
        var jpegAgain = Make("IMG_4198 (1).JPG", contentHash: "J", taken: Shot, format: "JPEG", quality: 94, size: 6_000, signature: Signature(0.1));
        // No preference given: the JPEG is the one kept.
        var group = DuplicateAnalysisService.Analyze([jpegAgain, heic, jpeg], ct: ct).Duplicates.Single();
        await Assert.That(group.Keeper).IsSameReferenceAs(jpeg);
        await Assert.That(group.Members.Select(m => (m.Photo, m.Match))).IsEquivalentTo(new[] { (jpegAgain, MatchKind.Identical), (heic, MatchKind.SamePicture) }, EqualityComparer<(Photo, MatchKind)>.Default, CollectionOrdering.Matching);
        await Assert.That(group.ReclaimableBytes).IsEqualTo(9_000);
    }

    [Test]
    public async Task When_Originals_Are_Preferred_The_Camera_Original_Is_Kept_And_Its_Conversions_Go(CancellationToken ct)
    {
        var heic = Make("IMG_4198.HEIC", taken: Shot, size: 3_000);
        var jpeg = Make("IMG_4198.JPG", contentHash: "J", taken: Shot, format: "JPEG", quality: 94, size: 6_000, signature: Signature(0.1));
        var jpegAgain = Make("IMG_4198 (1).JPG", contentHash: "J", taken: Shot, format: "JPEG", quality: 94, size: 6_000, signature: Signature(0.1));
        var group = DuplicateAnalysisService.Analyze([jpegAgain, jpeg, heic], new PhotoRanking(FormatPreference.CameraOriginal), ct: ct).Duplicates.Single();
        await Assert.That(group.Keeper).IsSameReferenceAs(heic);
        await Assert.That(group.Members.Select(m => m.Photo)).IsEquivalentTo(new[] { jpeg, jpegAgain }, EqualityComparer<Photo>.Default, CollectionOrdering.Matching);
        foreach (var m in group.Members) await Assert.That(m.Match).IsEqualTo(MatchKind.SamePicture);
        await Assert.That(group.ReclaimableBytes).IsEqualTo(12_000);
    }

    [Test]
    public async Task Burst_Frames_Are_Offered_For_Review_Not_Removal(CancellationToken ct)
    {
        var first = Make("IMG_6527.JPG", taken: Shot, format: "JPEG");
        var second = Make("IMG_6528.JPG", taken: Shot.AddMilliseconds(54), format: "JPEG");
        var third = Make("IMG_6529.JPG", taken: Shot.AddMilliseconds(166), format: "JPEG");
        var analysis = DuplicateAnalysisService.Analyze([third, first, second], ct: ct);
        await Assert.That(analysis.Duplicates).IsEmpty();
        var group = analysis.Similar.Single();
        await Assert.That(group.Keeper).IsSameReferenceAs(first);
        await Assert.That(group.Members.Count).IsEqualTo(2);
        foreach (var m in group.Members) await Assert.That(m.Match).IsEqualTo(MatchKind.Similar);
    }

    [Test]
    public async Task A_Photo_Already_Set_To_Go_With_Its_Original_Is_Not_Offered_As_A_Look_Alike(CancellationToken ct)
    {
        var heic = Make("IMG_0001.HEIC", taken: Shot);
        var jpeg = Make("IMG_0001.JPG", taken: Shot, format: "JPEG");
        var burst = Make("IMG_0002.HEIC", taken: Shot.AddMilliseconds(100));
        var analysis = DuplicateAnalysisService.Analyze([jpeg, burst, heic], KeepJpeg, ct: ct);
        await Assert.That(analysis.Duplicates.Single().Members.Single().Photo).IsSameReferenceAs(heic);
        var similar = analysis.Similar.Single();
        await Assert.That(similar.Keeper).IsSameReferenceAs(jpeg);
        await Assert.That(similar.Members.Single().Photo).IsSameReferenceAs(burst);
    }

    [Test]
    public async Task Every_Member_Was_Compared_With_The_Keeper_Itself(CancellationToken ct)
    {
        // b matches both a and c, but a and c are too far apart to match each other.
        // Chaining through b would remove c on the strength of a photo that is itself being removed.
        var a = Make("a.heic", hash: 0x00, taken: Shot);
        var b = Make("b.jpg", hash: 0x3F, taken: Shot, format: "JPEG", width: 2016, height: 1512);
        var c = Make("c.jpg", hash: 0xFFF, taken: Shot, format: "JPEG", width: 1008, height: 756);
        var analysis = DuplicateAnalysisService.Analyze([c, b, a], ct: ct);
        var group = analysis.Duplicates.Single();
        await Assert.That(group.Keeper).IsSameReferenceAs(a);
        await Assert.That(group.Members.Single().Photo).IsSameReferenceAs(b);
        await Assert.That(analysis.Duplicates.SelectMany(g => g.Members)).DoesNotContain(m => m.Photo == c);
    }

    [Test]
    public async Task A_Copy_Marked_Keep_Stays_In_The_Group_But_Is_Not_Removable(CancellationToken ct)
    {
        var keeper = Make("IMG_0001.JPG", taken: Shot, format: "JPEG", quality: 95);
        var keptCopy = Make("IMG_0001 resaved.JPG", taken: Shot, format: "JPEG", quality: 80, size: 700, kept: true);
        var copy = Make("IMG_0001 small.JPG", taken: Shot, format: "JPEG", width: 1600, height: 1200, size: 300);
        var group = DuplicateAnalysisService.Analyze([keptCopy, copy, keeper], ct: ct).Duplicates.Single();
        await Assert.That(group.Keeper).IsSameReferenceAs(keeper);
        await Assert.That(group.Members.Count).IsEqualTo(2);
        await Assert.That(group.Removable.Single()).IsSameReferenceAs(copy);
        await Assert.That(group.ReclaimableBytes).IsEqualTo(300);
    }

    [Test]
    public async Task Groups_Freeing_The_Most_Space_Come_First_And_Unhashed_Photos_Are_Ignored(CancellationToken ct)
    {
        var smallA = Make("a1.jpg", contentHash: "A", hash: PictureA, size: 10);
        var smallB = Make("a2.jpg", contentHash: "A", hash: PictureA, size: 10);
        var bigA = Make("b1.jpg", contentHash: "B", hash: PictureB, size: 9_000);
        var bigB = Make("b2.jpg", contentHash: "B", hash: PictureB, size: 9_000);
        var unhashed = Make("c.jpg", hash: PictureC); unhashed.ContentHash = null;
        var blank = Make("d.jpg", hash: PictureC); blank.ContentHash = " ";
        var analysis = DuplicateAnalysisService.Analyze([smallA, smallB, unhashed, blank, bigA, bigB], ct: ct);
        await Assert.That(analysis.Duplicates.Select(g => g.ReclaimableBytes)).IsEquivalentTo(new long[] { 9_000, 10 }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task Undecodable_Files_Are_Still_Matched_When_Identical(CancellationToken ct)
    {
        var a = Make("broken.heic", contentHash: "X"); a.Signature = null; a.PerceptualHash = null;
        var b = Make("broken (1).heic", contentHash: "X"); b.Signature = null; b.PerceptualHash = null;
        var decoded = Make("fine.heic");
        var group = DuplicateAnalysisService.Analyze([a, b, decoded], ct: ct).Duplicates.Single();
        await Assert.That(group.Keeper).IsSameReferenceAs(a);
    }

    [Test]
    public async Task Pictures_Not_To_Be_Compared_By_Their_Pixels_Are_Matched_Only_When_Identical(CancellationToken ct)
    {
        // Alike in all that was measured, their hashes too, and read the same way.
        var a = Make("cmyk.jpg", contentHash: "X"); a.Signature = null;
        var b = Make("cmyk (1).jpg", contentHash: "X"); b.Signature = null;
        var savedAgain = Make("cmyk-again.jpg", contentHash: "Y"); savedAgain.Signature = null;
        var analysis = DuplicateAnalysisService.Analyze([a, b, savedAgain], ct: ct);
        await Assert.That(analysis.Duplicates.Single().Members.Select(m => m.Photo)).IsEquivalentTo([b]);
        await Assert.That(analysis.Similar).IsEmpty();
    }

    [Test]
    public async Task Identical_Videos_Form_A_Group_And_Unread_Ones_Are_Left_Out(CancellationToken ct)
    {
        var first = Video("clip.MOV", folder: "a", contentHash: "V");
        var second = Video("clip.MOV", folder: "b", contentHash: "V");
        var unread = Video("other.MOV"); // its size was shared with nothing, so it was never hashed
        var analysis = DuplicateAnalysisService.Analyze([second, unread, first], ct: ct);
        var group = analysis.Duplicates.Single();
        await Assert.That(group.Keeper).IsSameReferenceAs(first);
        await Assert.That((group.Members.Single().Photo, group.Members[0].Match)).IsEqualTo((second, MatchKind.Identical));
        await Assert.That(analysis.Similar).IsEmpty();
    }

    [Test]
    public async Task A_Live_Photos_Video_Travels_With_Its_Picture_And_Is_Not_Matched_On_Its_Own(CancellationToken ct)
    {
        // One Live Photo imported twice: once as HEIC, once converted to JPEG, each with the same video.
        var heic = Make("IMG_1.HEIC", folder: "a", taken: Shot); heic.LivePhotoId = "LIVE-1";
        var jpeg = Make("IMG_1.JPG", folder: "b", taken: Shot, format: "JPEG"); jpeg.LivePhotoId = "LIVE-1";
        var videoA = Video("IMG_1.MOV", folder: "a", contentHash: "M", livePhotoId: "live-1");
        var videoB = Video("IMG_1.MOV", folder: "b", contentHash: "M", livePhotoId: "LIVE-1");

        var analysis = DuplicateAnalysisService.Analyze([videoA, heic, videoB, jpeg], KeepJpeg, ct: ct);

        // Matched on their own, one video would be removed as a copy of the other, and the other would
        // then leave with the HEIC it belongs to: both gone.
        var group = analysis.Duplicates.Single();
        await Assert.That(group.Keeper).IsSameReferenceAs(jpeg);
        await Assert.That(group.Members.Single().Photo).IsSameReferenceAs(heic);
    }

    [Test]
    public async Task A_Video_Without_Its_Picture_Beside_It_Is_Matched_Like_Any_Other_File(CancellationToken ct)
    {
        var picture = Make("IMG_1.HEIC", folder: "a", taken: Shot); picture.LivePhotoId = "LIVE-1";
        var itsVideo = Video("IMG_1.MOV", folder: "a", contentHash: "M", livePhotoId: "LIVE-1");
        var strayCopy = Video("IMG_1.MOV", folder: "elsewhere", contentHash: "M", livePhotoId: "LIVE-1");
        var strayCopyAgain = Video("IMG_1 (1).MOV", folder: "elsewhere", contentHash: "M", livePhotoId: "LIVE-1");
        // Same name, same folder as the picture, but another Live Photo's identifier: not this picture's video.
        var unrelated = Video("IMG_1.MOV", folder: "b", contentHash: "U", livePhotoId: "OTHER");
        var besideUnrelated = Make("IMG_1.JPG", folder: "b", contentHash: "P2", hash: PictureB); besideUnrelated.LivePhotoId = "LIVE-9";
        var unrelatedCopy = Video("copy.MOV", folder: "b", contentHash: "U", livePhotoId: "OTHER");

        var analysis = DuplicateAnalysisService.Analyze([picture, itsVideo, strayCopy, strayCopyAgain, unrelated, besideUnrelated, unrelatedCopy], ct: ct);

        await Assert.That(analysis.Duplicates.Count).IsEqualTo(2);
        var strays = analysis.Duplicates.Single(g => g.Keeper.ContentHash == "M");
        await Assert.That((strays.Keeper, strays.Members.Single().Photo)).IsEqualTo((strayCopy, strayCopyAgain));
        var others = analysis.Duplicates.Single(g => g.Keeper.ContentHash == "U");
        await Assert.That(others.Members.Count + 1).IsEqualTo(2);
        await Assert.That(analysis.Duplicates.SelectMany(g => g.Members.Select(m => m.Photo).Append(g.Keeper))).DoesNotContain(p => p == itsVideo);
    }

    [Test]
    public async Task Analysis_Is_Reused_Until_The_Photos_Change(CancellationToken ct)
    {
        var repo = new InMemoryPhotoRepository();
        await repo.AddOrUpdateAsync(Make("a.jpg", contentHash: "A"), ct);
        await repo.AddOrUpdateAsync(Make("b.jpg", contentHash: "A"), ct);
        var service = new DuplicateAnalysisService(repo, KeepJpeg);

        var first = await service.GetAsync(ct);
        await Assert.That(first.Duplicates).HasSingleItem();
        await Assert.That(await service.GetAsync(ct)).IsSameReferenceAs(first);

        await repo.DeleteAsync(first.Duplicates[0].Members[0].Photo.Id, ct);
        var afterChange = await service.GetAsync(ct);
        await Assert.That(afterChange).IsNotSameReferenceAs(first);
        await Assert.That(afterChange.Duplicates).IsEmpty();
    }

    [Test]
    public async Task Reads_The_Photos_Once_Per_Version(CancellationToken ct)
    {
        var repo = new Mock<IPhotoRepository>();
        repo.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new List<Photo>());
        var service = new DuplicateAnalysisService(repo.Object);
        await service.GetAsync(ct);
        await service.GetAsync(ct);
        repo.Verify(r => r.GetAllAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task A_Record_Whose_Hash_Cannot_Be_Read_Is_Compared_With_Nothing(CancellationToken ct)
    {
        var unreadable = Make("damaged.jpg"); unreadable.PerceptualHash = "not a hash";

        var analysis = DuplicateAnalysisService.Analyze([Make("a.jpg"), unreadable], ct: ct);

        await Assert.That(analysis.Duplicates).IsEmpty();
        await Assert.That(analysis.Similar).IsEmpty();
    }

    [Test]
    [Arguments(2)]
    [Arguments(8)]
    [Arguments(0)]
    public async Task The_Groups_And_Their_Order_Are_The_Same_However_Many_Pictures_Are_Compared_At_Once(int atOnce, CancellationToken ct)
    {
        var library = LookAlikes(600);

        var oneByOne = DuplicateAnalysisService.Analyze(library, atOnce: 1, ct: ct);
        var together = DuplicateAnalysisService.Analyze(library, atOnce: atOnce, ct: ct);

        await Assert.That(oneByOne.Duplicates.Count).IsGreaterThan(20);
        await Assert.That(oneByOne.Similar.Count).IsGreaterThan(20);
        await Assert.That(InWords(together)).IsEquivalentTo(InWords(oneByOne), CollectionOrdering.Matching);
    }

    [Test]
    public async Task Grouping_Stops_When_It_Is_Asked_To(CancellationToken ct)
        => await Assert.That(() => DuplicateAnalysisService.Analyze(LookAlikes(24), ct: new CancellationToken(canceled: true))).Throws<OperationCanceledException>();

    [Test]
    public async Task An_Analysis_Stopped_Part_Way_Is_Made_Whole_For_The_Next_To_Ask(CancellationToken ct)
    {
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var repo = new Mock<IPhotoRepository>();
        // The caller goes away once the photos have been read, before they are grouped.
        repo.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).Callback(caller.Cancel).ReturnsAsync(LookAlikes(24));
        var service = new DuplicateAnalysisService(repo.Object);

        await Assert.ThrowsAsync<OperationCanceledException>(() => service.GetAsync(caller.Token));

        var whole = await service.GetAsync(ct);
        await Assert.That(whole.Duplicates.Count + whole.Similar.Count).IsGreaterThan(0);
    }

    // Shots in runs of six, each run one scene: hashes a few bits apart, some pairs one capture and some only alike.
    private static List<Photo> LookAlikes(int count)
    {
        var random = new Random(1);
        var library = new List<Photo>();
        ulong scene = 0;
        var picture = new byte[32 * 32 * 3];
        for (int i = 0; i < count; i++)
        {
            if (i % 6 == 0)
            {
                scene = (ulong)random.NextInt64();
                random.NextBytes(picture);
            }
            var photo = Make($"{i}.jpg", contentHash: $"{i}", hash: scene ^ (1UL << random.Next(64)), taken: Shot.AddMinutes(i / 6).AddSeconds(i % 6 / 2));
            photo.Signature = [.. picture];
            library.Add(photo);
        }
        return library;
    }

    // Each group as text: the one kept, then each that goes, how it matched and how far apart they are.
    private static List<string> InWords(DuplicateAnalysis analysis) => [.. analysis.Duplicates.Concat(analysis.Similar).Select(g =>
        $"{g.Keeper.FileName}: {string.Join(", ", g.Members.Select(m => $"{m.Photo.FileName} {m.Match} {m.HashDistance} {m.Difference:R}"))}")];

    [Test]
    public async Task Live_Photo_Halves_Recorded_By_Name_Alone_Are_Still_Paired(CancellationToken ct)
    {
        // A scan always records full paths; a record without one must still not stop an analysis.
        var picture = new Photo { SourcePath = "IMG_1.HEIC", FileName = "IMG_1.HEIC", ContentHash = "P", LivePhotoId = "LIVE-1" };
        var itsVideo = new Photo { SourcePath = "IMG_1.MOV", FileName = "IMG_1.MOV", ContentHash = "M", LivePhotoId = "LIVE-1" };
        var pathless = new Photo { SourcePath = "", FileName = "IMG_2.MOV", ContentHash = "N", LivePhotoId = "LIVE-2" };
        var strayCopy = Video("IMG_1.MOV", folder: "elsewhere", contentHash: "M", livePhotoId: "LIVE-1");

        var analysis = DuplicateAnalysisService.Analyze([picture, itsVideo, pathless, strayCopy], ct: ct);

        await Assert.That(analysis.Duplicates).IsEmpty(); // the video beside its picture is not matched on its own
        await Assert.That(analysis.Similar).IsEmpty();
    }

    // ---- a HEIC this device cannot read, and the JPEG made from it

    [Test]
    [Arguments(FormatPreference.WidelyCompatible)]
    [Arguments(FormatPreference.CameraOriginal)]
    public async Task A_Heic_That_Waits_Stays_And_The_Jpegs_Made_From_It_Go_Whatever_Format_Is_Preferred(FormatPreference preference, CancellationToken ct)
    {
        var (heic, jpeg) = Converted();
        var heicAgain = Waiting("IMG_0001 (1).HEIC", contentHash: heic.ContentHash, taken: Shot);
        heicAgain.Details = heic.Details;
        var jpegAgain = jpeg.MovedTo(Path.Combine("elsewhere", "IMG_0001.JPG"));
        // The same capture made into a JPEG a second time, at another quality.
        var second = Make("IMG_0001-2.JPG", taken: Shot, format: "JPEG", quality: 60);
        second.Details = heic.Details;

        var analysis = DuplicateAnalysisService.Analyze([jpeg, second, heicAgain, jpegAgain, heic], new PhotoRanking(preference), ct: ct);

        var group = analysis.Duplicates.Single();
        await Assert.That(group.Keeper).IsSameReferenceAs(heic);
        await Assert.That(group.Members.Select(m => (m.Photo, m.Match))).IsEquivalentTo(
            [(heicAgain, MatchKind.Identical), (jpeg, MatchKind.ByDetails), (jpegAgain, MatchKind.ByDetails), (second, MatchKind.ByDetails)]);
        await Assert.That(analysis.Similar).IsEmpty();
    }

    [Test]
    public async Task Once_The_Heic_Can_Be_Read_The_Pixels_Decide_And_The_Usual_Choice_Is_Made(CancellationToken ct)
    {
        var (heic, jpeg) = Converted();
        var read = Make(heic.FileName, taken: Shot);
        read.Details = heic.Details;
        var group = DuplicateAnalysisService.Analyze([read, jpeg], KeepJpeg, ct: ct).Duplicates.Single();
        await Assert.That((group.Keeper, group.Members.Single().Match)).IsEqualTo((jpeg, MatchKind.SamePicture));

        // Its details say it is a copy, and its pixels that it is not.
        var edited = Make(heic.FileName, taken: Shot, signature: Signature(1));
        edited.Details = heic.Details;
        await Assert.That(DuplicateAnalysisService.Analyze([edited, jpeg], KeepJpeg, ct: ct).Duplicates).IsEmpty();
    }

    [Test]
    public async Task Frames_Of_A_Burst_Are_Matched_Each_With_Its_Own_Jpeg(CancellationToken ct)
    {
        var (first, itsJpeg) = Converted("IMG_0001", Details(id: "A"));
        var (next, nextJpeg) = Converted("IMG_0002", Details(id: "B"));
        // The next frame's JPEG alone, its HEIC left on the phone.
        var third = Converted("IMG_0003", Details(id: "C")).Jpeg;
        var analysis = DuplicateAnalysisService.Analyze([first, itsJpeg, next, nextJpeg, third], ct: ct);
        await Assert.That(analysis.Duplicates.Select(g => (g.Keeper, g.Members.Single().Photo))).IsEquivalentTo([(first, itsJpeg), (next, nextJpeg)]);
    }

    [Test]
    public async Task Panoramas_Which_Name_No_Capture_Are_Matched_By_Their_Moment(CancellationToken ct)
    {
        // Each says the very same of itself as the others.
        var said = Details(id: null, customRendered: 6, editRecord: null);
        var (first, itsJpeg) = Converted("IMG_0001", said);
        var (next, nextJpeg) = Converted("IMG_0002", said);
        next.TakenOn = nextJpeg.TakenOn = Shot.AddMinutes(1);
        var (untimed, untimedJpeg) = Converted("IMG_0003", said);
        untimed.TakenOn = untimedJpeg.TakenOn = null;
        var analysis = DuplicateAnalysisService.Analyze([first, itsJpeg, next, nextJpeg, untimed], ct: ct);
        await Assert.That(analysis.Duplicates.Select(g => (g.Keeper, g.Members.Single().Photo))).IsEquivalentTo([(first, itsJpeg), (next, nextJpeg)]);
        await Assert.That(DuplicateAnalysisService.Analyze([untimed, untimedJpeg], ct: ct).Duplicates).IsEmpty();
    }

    [Test]
    public async Task The_Jpeg_Of_An_Edited_Version_Is_Not_A_Copy_Of_The_Original(CancellationToken ct)
    {
        // As iOS 27 writes them: the edit keeps the capture's identifier and moment, and its JPEG has the original's name.
        var original = Converted("IMG_0001").Heic;
        var (edit, jpegOfEdit) = Converted("IMG_E0001", Details(editRecord: "edited"));
        jpegOfEdit = jpegOfEdit.MovedTo(Path.Combine("photos", "IMG_0001.JPG"));
        var analysis = DuplicateAnalysisService.Analyze([original, edit, jpegOfEdit], ct: ct);
        await Assert.That(analysis.Duplicates).IsEmpty();
        await Assert.That(analysis.Similar).IsEmpty();
    }

    [Test]
    public async Task What_Was_Matched_Only_With_The_Jpeg_Is_Left_Alone_While_The_Heic_Waits(CancellationToken ct)
    {
        // Nobody can see whether these show what the HEIC does: neither goes with it, nor is offered beside it.
        var (heic, jpeg) = Converted();
        var smaller = Make("small.JPG", taken: Shot, format: "JPEG", width: 1600, height: 1200);
        var nextShot = Make("next.JPG", taken: Shot.AddSeconds(1), format: "JPEG");
        var analysis = DuplicateAnalysisService.Analyze([jpeg, smaller, nextShot, heic], ct: ct);
        await Assert.That(analysis.Duplicates.Single().Members.Select(m => m.Photo)).IsEquivalentTo([jpeg]);
        await Assert.That(analysis.Similar.SelectMany(g => g.Members.Select(m => m.Photo).Append(g.Keeper))).IsEquivalentTo([smaller, nextShot]);
    }
}
