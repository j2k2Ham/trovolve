using Trovolve.Domain.Services;
using Trovolve.Infrastructure.Imaging;
using Trovolve.Tests.LastingCheck;

namespace Trovolve.Tests.Infrastructure;

/// <summary>What a phone's app writes of the stand-in set, read back as the lasting check reads it.</summary>
public class StandInReadingsTests
{
    [Test]
    public async Task Every_Picture_Is_Read_And_Written_Down_Or_Said_Why_Not(CancellationToken ct)
    {
        var folder = Directory.CreateTempSubdirectory("trovolve-stand-in");
        try
        {
            var set = folder.CreateSubdirectory("set");
            var jpeg = JpegWriter.Write(new byte[64 * 48 * 3], 64, 48, 90);
            await File.WriteAllBytesAsync(Path.Combine(set.CreateSubdirectory("originals").FullName, "IMG_1.JPG"), jpeg, ct);
            await File.WriteAllTextAsync(Path.Combine(set.FullName, "notes.jpg"), "not a picture", ct);
            var to = Path.Combine(folder.FullName, StandInReadings.FileName);

            byte[] camera = [1, 2, 3];
            await File.WriteAllBytesAsync(Path.Combine(set.FullName, "DSC1.HIF"), camera, ct);
            var pictures = new WaitingAnalyzer { NeverRead = { (camera, WaitingReason.Camera) } };

            await Assert.That(await StandInReadings.WriteAsync(pictures, set.FullName, to, ct)).IsEqualTo(3);

            var (readings, unread) = PhoneReadings.Of(await File.ReadAllLinesAsync(to, ct));
            var measured = await MagickPictureDecoder.Analyzer.AnalyzeAsync(new MemoryStream(jpeg), ct);
            var read = readings["originals/IMG_1.JPG"];
            await Assert.That((readings.Count, read.Width, read.Height, read.Hash, read.Sharpness, read.ReadBy)).IsEqualTo((1, 64, 48, measured.PerceptualHash, measured.Sharpness!.Value, measured.ReadBy));
            await Assert.That(read.Signature.AsSpan().SequenceEqual(measured.Signature)).IsTrue();
            await Assert.That(unread["notes.jpg"]).StartsWith("It is not a picture Trovolve reads");
            // One that waits is told apart from one that is only unreadable.
            await Assert.That(PhoneReadings.NotRead(await File.ReadAllLinesAsync(to, ct))).IsEquivalentTo(new Dictionary<string, WaitingReason?> { ["notes.jpg"] = null, ["DSC1.HIF"] = WaitingReason.Camera });
            // Under its own name only once it is whole.
            await Assert.That(folder.GetFiles().Select(f => f.Name)).IsEquivalentTo([StandInReadings.FileName]);
        }
        finally { TestFiles.Remove(folder); }
    }
}
