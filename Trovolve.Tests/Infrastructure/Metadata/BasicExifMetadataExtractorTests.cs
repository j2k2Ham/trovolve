using MetadataExtractor.Formats.Exif;
using Trovolve.Infrastructure.Metadata;
using Trovolve.Domain.Entities;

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

    private sealed class StoppingStream : MemoryStream
    {
        public override int Read(byte[] buffer, int offset, int count) => throw new OperationCanceledException();
        public override int Read(Span<byte> buffer) => throw new OperationCanceledException();
    }
}
