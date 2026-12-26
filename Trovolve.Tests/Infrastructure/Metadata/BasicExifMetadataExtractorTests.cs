using MetadataExtractor.Formats.Exif;
using MetadataExtractor.Formats.Exif.Makernotes;
using Trovolve.Infrastructure.Metadata;
using Trovolve.Domain.Entities;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Tests.Infrastructure.Metadata;

/// <summary>Reading what a picture says about itself into its record.</summary>
public class BasicExifMetadataExtractorTests
{
    [Test]
    public async Task Extract_Does_Not_Throw_On_NonImage(CancellationToken ct)
    {
        var extractor = new BasicExifMetadataExtractor();
        var photo = new Photo { SourcePath = "x", FileName = "y", FileSizeBytes = 1, Set = PhotoSet.Primary };
        await using var ms = new MemoryStream(new byte[]{1,2,3,4}); // not a real image
        await extractor.ExtractAsync(photo, ms, ct);
        await Assert.That(photo.TakenOn).IsNull();
    }

    [Test]
    public async Task A_Scan_Being_Stopped_Is_Not_Taken_For_A_File_Without_Details(CancellationToken ct)
    {
        var photo = new Photo { SourcePath = "x", FileName = "y", FileSizeBytes = 1, Set = PhotoSet.Primary };
        await using var stopping = new StoppingStream();
        await Assert.ThrowsAsync<OperationCanceledException>(() => new BasicExifMetadataExtractor().ExtractAsync(photo, stopping, ct));
    }

    [Test]
    public async Task A_Picture_That_Waits_Is_As_Large_As_Its_File_Says_As_Nothing_Has_Decoded_It(CancellationToken ct)
    {
        var details = new ExifSubIfdDirectory();
        details.Set(ExifDirectoryBase.TagExifImageWidth, 4032);
        details.Set(ExifDirectoryBase.TagExifImageHeight, 3024);
        Photo waiting = TestPhotos.Waiting(), decoded = TestPhotos.Make(width: 1600, height: 1200);
        BasicExifMetadataExtractor.Read(waiting, [details]);
        BasicExifMetadataExtractor.Read(decoded, [details]);
        await Assert.That((waiting.Width, waiting.Height, decoded.Width, decoded.Height)).IsEqualTo((4032, 3024, 1600, 1200));
    }

    // ---- what an iPhone writes of a capture

    [Test]
    public async Task What_An_IPhone_Writes_Of_A_Capture_Is_Kept_And_Nothing_Of_Another_Cameras(CancellationToken ct)
    {
        await Assert.That(Read(Written(record: AppleRecord.Of(("5", AppleRecord.Whole(1))))).Details! with { EditRecord = null })
            .IsEqualTo(new CaptureDetails("7A1C", 0, 6, null, 1, 4032, 3024, "27.2.1"));
        // An iPhone's file that says nothing more has nothing to match by, but is no error.
        await Assert.That(Read([MainOf("Apple")]).Details).IsEqualTo(new CaptureDetails(null, null, null, null, null, null, null, null));
        await Assert.That(Read([MainOf("Canon"), .. Written()]).Details).IsNull();
        await Assert.That(Read([]).Details).IsNull();
    }

    [Test]
    public async Task An_Identifier_Of_Blanks_Is_None(CancellationToken ct)
    {
        await Assert.That(Read(Written(id: " ")).Details!.PhotoIdentifier).IsNull();
        await Assert.That(Read(Written(id: " 7A1C ")).Details!.PhotoIdentifier).IsEqualTo("7A1C");
    }

    [Test]
    public async Task A_File_Cannot_Fill_The_Database_With_What_It_Says_Of_Itself(CancellationToken ct)
    {
        await Assert.That(Read(Written(id: new string('7', 100))).Details!.PhotoIdentifier).Length().IsEqualTo(100);
        await Assert.That(Read(Written(id: new string('7', 101))).Details).IsNull();
        await Assert.That(Read(Written(software: new string('7', 101))).Details).IsNull();
    }

    [Test]
    public async Task Apples_Record_Reads_The_Same_However_A_File_Packs_It_And_Otherwise_Once_The_Picture_Is_Edited(CancellationToken ct)
    {
        (string, byte[])[] unedited = [("0", AppleRecord.Whole(1)), ("1", AppleRecord.Real(0)), ("11", [0x08]), ("5", AppleRecord.Whole(1))];
        var asTaken = RecordOf(AppleRecord.Of(unedited));
        await Assert.That(asTaken).IsNotNull();
        // A conversion writes the entries in another order, and each value apart where the camera wrote equal ones once.
        await Assert.That(RecordOf(AppleRecord.Of([.. unedited.Reverse()]))).IsEqualTo(asTaken);
        await Assert.That(RecordOf(AppleRecord.Of(unedited, once: true))).IsEqualTo(asTaken);
        await Assert.That(RecordOf(AppleRecord.Of(unedited, wide: true))).IsEqualTo(asTaken);
        // As iOS 27 leaves it after an edit: one value another, and some entries gone.
        await Assert.That(RecordOf(AppleRecord.Of(("0", AppleRecord.Whole(1)), ("1", AppleRecord.Real(0)), ("11", [0x08]), ("5", AppleRecord.Whole(0))))).IsNotNull().And.IsNotEqualTo(asTaken);
        await Assert.That(RecordOf(AppleRecord.Of(unedited[..3]))).IsNotNull().And.IsNotEqualTo(asTaken);
    }

    /// <summary>Apple's record as nothing would write it, and so as a damaged file may have it.</summary>
    public static IEnumerable<Func<(string What, byte[] Record)>> Damaged()
    {
        byte[] Of() => AppleRecord.Of(("5", AppleRecord.Whole(1)), ("6", AppleRecord.Real(1)));
        // Its last 32 bytes say how wide its numbers are, which entry holds the rest, and where the list of places is.
        byte[] With(int fromEnd, byte value) { var bytes = Of(); bytes[^fromEnd] = value; return bytes; }
        yield return () => ("empty", []);
        yield return () => ("cut short", Of()[..39]);
        yield return () => ("another kind of data", [.. "nothing!"u8, .. Of()[8..]]);
        yield return () => ("numbers of no width", With(26, 0));
        yield return () => ("numbers wider than such a record needs", With(26, 8));
        yield return () => ("many more entries than such a record has", With(25, 2));
        yield return () => ("a first entry it does not have", With(9, 200));
        yield return () => ("a list of places past its end", With(1, 250));
        yield return () => ("a list of places far past its end", With(8, 255));
        yield return () => ("a list of places over its own end", With(1, (byte)(Of().Length - 33)));
        yield return () => ("a text in place of the entries", With(9, 1));
        yield return () => ("no entries", AppleRecord.Of());
        yield return () => ("a value of a kind it never has", AppleRecord.Of(("5", [0xA0])));
        yield return () => ("a text too long to say so in a byte", AppleRecord.Of(("5", [0x5F, 0x10, 0x01, 0x41])));
        // The last value written, so that what it says of its length runs into the list of places and on past the end.
        yield return () => ("a value longer than the record", AppleRecord.Of(("5", [0x1A])));
        yield return () => ("more entries than there is room for", AppleRecord.Of(count: 14));
        yield return () => ("more entries than the first byte can say", AppleRecord.Of(count: 15));
        yield return () => ("an entry's place past its end", AppleRecord.Of(misplaced: true));
    }

    [Test]
    [MethodDataSource(nameof(Damaged))]
    public async Task A_Record_Of_Apples_That_Cannot_Be_Read_Leaves_The_Picture_With_Nothing_To_Match_By(string what, byte[] record, CancellationToken ct)
    {
        var photo = Read(Written(record: record));
        // It may be the mark of an edit, so the picture is not taken for one that has none.
        await Assert.That(photo.Details).IsNull().Because(what);
        await Assert.That(photo.CameraModel).IsEqualTo("iPhone");
    }

    [Test]
    public async Task No_Change_Of_A_Byte_Or_Two_In_Apples_Record_Is_An_Error(CancellationToken ct)
    {
        var record = AppleRecord.Of(("5", AppleRecord.Whole(1)), ("6", AppleRecord.Real(1)), ("11", [0x08]));
        var random = new Random(180);
        for (int i = 0; i < 20_000; i++)
        {
            byte[] changed = [.. record];
            changed[random.Next(changed.Length)] = (byte)random.Next(256);
            changed[random.Next(changed.Length)] = (byte)random.Next(256);
            // An error would end the test here.
            _ = Read(Written(record: changed[..random.Next(changed.Length + 1)]));
        }
        await Assert.That(RecordOf(record)).IsNotNull();
    }

    private static Photo Read(IReadOnlyList<MetadataExtractor.Directory> written)
    {
        var photo = TestPhotos.Waiting();
        BasicExifMetadataExtractor.Read(photo, written);
        return photo;
    }

    private static string? RecordOf(byte[] record) => Read(Written(record: record)).Details!.EditRecord;

    private static ExifIfd0Directory MainOf(string make)
    {
        var main = new ExifIfd0Directory();
        main.Set(ExifDirectoryBase.TagMake, make);
        return main;
    }

    private static MetadataExtractor.Directory[] Written(string id = "7A1C", byte[]? record = null, string software = "27.2.1")
    {
        var main = MainOf("Apple");
        main.Set(ExifDirectoryBase.TagModel, "iPhone");
        main.Set(ExifDirectoryBase.TagSoftware, software);
        main.Set(ExifDirectoryBase.TagOrientation, 1);
        var picture = new ExifSubIfdDirectory();
        picture.Set(ExifDirectoryBase.TagCustomRendered, 6);
        picture.Set(ExifDirectoryBase.TagExifImageWidth, 4032);
        picture.Set(ExifDirectoryBase.TagExifImageHeight, 3024);
        var apple = new AppleMakernoteDirectory();
        apple.Set(0x002B, id);
        apple.Set(0x0025, 0);
        if (record is not null) apple.Set(0x0054, record);
        return [main, picture, apple];
    }

    private sealed class StoppingStream : MemoryStream
    {
        public override int Read(byte[] buffer, int offset, int count) => throw new OperationCanceledException();
        public override int Read(Span<byte> buffer) => throw new OperationCanceledException();
    }
}
