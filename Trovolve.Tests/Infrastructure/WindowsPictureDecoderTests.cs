using Trovolve.Desktop.Imaging;
using Trovolve.Domain.Imaging;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Tests.Infrastructure;

/// <summary>
/// Which way each picture is read on Windows, and the name its record is given, with Windows' two decoders stood in for:
/// so that a HEIC is only ever compared with a JPEG when both were read the same way.
/// </summary>
public class WindowsPictureDecoderTests
{
    /// <summary>Stands in for Windows Imaging Component: a picture of one pixel, under the name it is told.</summary>
    /// <param name="readBy">The name of the way it says it read the picture; null for its main one.</param>
    private sealed class StandInWic(string? readBy = null) : IPictureDecoder
    {
        /// <summary>The formats it was asked for.</summary>
        public List<PictureFormat> Asked { get; } = [];

        /// <inheritdoc />
        public IReadOnlyList<string> Names => ["WIC", "WIC's colours"];

        /// <inheritdoc />
        public Task<DecodedPicture> DecodeAsync(byte[] picture, PictureFormat format, CancellationToken ct)
        {
            Asked.Add(format);
            return Task.FromResult(new DecodedPicture(1, 1, [7, 7, 7]) { ReadBy = readBy, MatchesByPixels = readBy is null });
        }
    }

    [Test]
    public async Task A_Heic_And_A_Jpeg_Are_Read_Under_One_Name(CancellationToken ct)
    {
        var wic = new StandInWic();
        var decoder = new WindowsPictureDecoder(StandInHevc.Of(9, 128, 128), wic);
        var heic = await decoder.DecodeAsync(new TestHeif().Write(), PictureFormat.Heic, ct);
        await Assert.That((heic.Width, heic.Rgb[0], heic.ReadBy, heic.MatchesByPixels)).IsEqualTo((6, (byte)9, (string?)null, true));
        await Assert.That(wic.Asked).IsEmpty();

        var jpeg = await decoder.DecodeAsync([1], PictureFormat.Jpeg, ct);
        await Assert.That((jpeg.Rgb[0], jpeg.ReadBy)).IsEqualTo(((byte)7, (string?)null));
        await Assert.That(wic.Asked).IsEquivalentTo([PictureFormat.Jpeg]);
        // Not a name a library may already hold, from when Windows read HEIC itself.
        await Assert.That(decoder.Names).IsEquivalentTo(["Windows, Trovolve's HEIC and colours", "Windows, its own HEIF", "WIC's colours"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_Heic_The_Reader_Leaves_Goes_To_Windows_Under_A_Name_Of_Its_Own(CancellationToken ct)
    {
        var file = new TestHeif { Kind = "iden" }.Write();
        var read = await new WindowsPictureDecoder(StandInHevc.Of(9, 128, 128), new StandInWic()).DecodeAsync(file, PictureFormat.Heic, ct);
        await Assert.That((read.Rgb[0], read.ReadBy, read.MatchesByPixels)).IsEqualTo(((byte)7, "Windows, its own HEIF", true));
        // Unless Windows had to convert its colours too, which is never to be compared.
        read = await new WindowsPictureDecoder(StandInHevc.Of(9, 128, 128), new StandInWic("WIC's colours")).DecodeAsync(file, PictureFormat.Heic, ct);
        await Assert.That((read.ReadBy, read.MatchesByPixels)).IsEqualTo(("WIC's colours", false));
    }

    [Test]
    public async Task An_Hdr_Photo_Is_Never_Left_To_Windows_Which_Would_Make_Its_Own_Of_It(CancellationToken ct)
    {
        var wic = new StandInWic();
        var decoder = new WindowsPictureDecoder(StandInHevc.Of(9, 128, 128), wic);
        foreach (var kind in new[] { "grid", "hvc1", "iden" })
        {
            var refused = await Assert.ThrowsExactlyAsync<UnreadableImageException>(() => decoder.DecodeAsync(new TestHeif { Kind = kind, Boxes = [TestHeif.Nclx(9, 16, 9)] }.Write(), PictureFormat.Heic, ct));
            await Assert.That(refused!.Message).IsEqualTo(HeifReader.HdrIsNotRead);
        }
        await Assert.That(wic.Asked).IsEmpty();
    }

    [Test]
    public async Task A_Heic_That_Is_Damaged_Or_That_Windows_Cannot_Decode_Is_Unreadable_And_Not_Tried_Another_Way(CancellationToken ct)
    {
        var wic = new StandInWic();
        var missing = new StandInHevc((_, _) => throw new UnreadableImageException("Install HEVC Video Extensions."));
        var decoder = new WindowsPictureDecoder(missing, wic);
        var refused = await Assert.ThrowsExactlyAsync<UnreadableImageException>(() => decoder.DecodeAsync(new TestHeif().Write(), PictureFormat.Heic, ct));
        await Assert.That(refused!.Message).IsEqualTo("Install HEVC Video Extensions.");
        await Assert.ThrowsExactlyAsync<UnreadableImageException>(() => decoder.DecodeAsync(new TestHeif().Write()[..60], PictureFormat.Heic, ct));
        await Assert.That(wic.Asked).IsEmpty();
    }
}
