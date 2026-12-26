using Trovolve.Domain.Entities;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Tests;

/// <summary>Builders for photo records and signatures used across tests.</summary>
internal static class TestPhotos
{
    /// <summary>The bytes of a picture's signature.</summary>
    public const int SignatureLength = Edge * Edge * 3;

    private const int Edge = ImageFingerprint.SignatureEdge;

    /// <summary>When the photos made here were taken, to the millisecond.</summary>
    public static readonly DateTime Shot = new(2024, 4, 7, 17, 35, 59, 648, DateTimeKind.Unspecified);

    /// <summary>A photo record with what a test needs said, the rest left plain.</summary>
    public static Photo Make(
        string name = "IMG_0001.HEIC",
        string? folder = null,
        string? contentHash = null,
        ulong hash = 0xF0F0F0F0F0F0F0F0,
        byte[]? signature = null,
        DateTime? taken = null,
        int width = 4032,
        int height = 3024,
        string format = "HEIC",
        int? quality = null,
        long size = 1_000_000,
        PhotoSet set = PhotoSet.Primary,
        bool kept = false,
        string? readBy = null,
        int version = 0)
        => new()
        {
            SourcePath = Path.Combine(folder ?? Path.Combine(Path.GetTempPath(), "photos"), name),
            FileName = name,
            FileSizeBytes = size,
            ContentHash = contentHash ?? name,
            PerceptualHash = hash.ToString("X16"),
            Signature = signature ?? Signature(),
            Width = width,
            Height = height,
            Format = format,
            EncodedQuality = quality,
            TakenOn = taken,
            Set = set,
            IsKept = kept,
            ReadBy = readBy,
            AnalysisVersion = version
        };

    /// <summary>The record of a HEIC this device cannot read yet, as a scan leaves it: its bytes and its details, and nothing of what it shows.</summary>
    public static Photo Waiting(string name = "IMG_0001.HEIC", string? folder = null, string? contentHash = null, DateTime? taken = null, int version = 0)
        => new()
        {
            SourcePath = Path.Combine(folder ?? Path.Combine(Path.GetTempPath(), "photos"), name),
            FileName = name,
            FileSizeBytes = 1_000_000,
            ContentHash = contentHash ?? name,
            Format = "HEIC",
            TakenOn = taken,
            Set = PhotoSet.Primary,
            Waiting = WaitingReason.Hevc,
            AnalysisVersion = version
        };

    /// <summary>What an iPhone on iOS 27 writes of a capture, into the HEIC and into a JPEG made from it.</summary>
    public static CaptureDetails Details(string? id = "7A1C", int? sceneFlags = null, int? customRendered = null, string? editRecord = "unedited", int? orientation = 1, int? width = 4032, int? height = 3024, string? software = "27.2.1")
        => new(id, sceneFlags, customRendered, editRecord, orientation, width, height, software);

    /// <summary>A HEIC that waits, <c>name.HEIC</c>, and the JPEG made from it, <c>name.JPG</c>, as a scan records them.</summary>
    public static (Photo Heic, Photo Jpeg) Converted(string name = "IMG_0001", CaptureDetails? details = null)
    {
        Photo heic = Waiting($"{name}.HEIC", taken: Shot), jpeg = Make($"{name}.JPG", taken: Shot, format: "JPEG", quality: 90, size: 3_000_000);
        (heic.Width, heic.Height) = (jpeg.Width, jpeg.Height);
        heic.Details = jpeg.Details = details ?? Details();
        return (heic, jpeg);
    }

    /// <summary>A video record as a scan leaves it: never decoded, and hashed only when its size is shared.</summary>
    public static Photo Video(string name, string? folder = null, string? contentHash = null, string? livePhotoId = null, long size = 5_000_000, PhotoSet set = PhotoSet.Primary)
        => new()
        {
            SourcePath = Path.Combine(folder ?? Path.Combine(Path.GetTempPath(), "photos"), name),
            FileName = name,
            FileSizeBytes = size,
            ContentHash = contentHash,
            Format = Path.GetExtension(name).TrimStart('.').ToUpperInvariant(),
            LivePhotoId = livePhotoId,
            Set = set
        };

    /// <summary>
    /// A shaded signature that differs from the default one by about <paramref name="difference"/> grey levels of luma on
    /// average, its brightness and contrast as they were: spots a little lighter and darker, spread over the picture.
    /// </summary>
    public static byte[] Signature(double difference = 0)
    {
        const int cells = Edge * Edge;
        var changed = (int)Math.Round(cells * difference / 10);
        var change = new int[cells];
        for (int i = 0; i < changed; i++) change[i * 331 % cells] = i % 2 == 0 ? 10 : -10;
        return Grey((x, y) => Scene(x, y) + change[y * Edge + x]);
    }

    /// <summary>
    /// How bright the default picture is at a column and row of its 32 by 32 cells: broad stripes, lighter toward the foot
    /// and the right, 116.5 on average.
    /// </summary>
    public static double Scene(int x, int y) => 40 + x + 2 * y + (x / 8 % 2 == 0 ? 0 : 60);

    /// <summary>The signature of a grey picture, each of its 32 by 32 cells as bright as <paramref name="level"/> says for its column and row.</summary>
    public static byte[] Grey(Func<int, int, double> level) => Colour((x, y) => (level(x, y), level(x, y), level(x, y)));

    /// <summary>The signature of a picture whose 32 by 32 cells have the colours <paramref name="colour"/> gives for each column and row.</summary>
    public static byte[] Colour(Func<int, int, (double Red, double Green, double Blue)> colour)
    {
        var bytes = new byte[SignatureLength];
        for (int i = 0; i < SignatureLength / 3; i++)
        {
            var (red, green, blue) = colour(i % Edge, i / Edge);
            (bytes[i * 3], bytes[i * 3 + 1], bytes[i * 3 + 2]) = ((byte)Math.Round(red), (byte)Math.Round(green), (byte)Math.Round(blue));
        }
        return bytes;
    }
}
