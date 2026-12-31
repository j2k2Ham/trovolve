using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Domain.Entities;

/// <summary>What a scan recorded about one picture or video: where it is, what it is, and what the person decided about it.</summary>
public class Photo
{
    /// <summary>Tells this record from every other; it stays the same when the file is moved.</summary>
    public PhotoId Id { get; init; } = PhotoId.New();
    /// <summary>The file's full path.</summary>
    public required string SourcePath { get; init; }
    /// <summary>The file's name, extension included.</summary>
    public required string FileName { get; init; }
    /// <summary>The file's size when it was scanned.</summary>
    public long FileSizeBytes { get; init; }
    /// <summary>Last write time of the file when it was scanned; with the size it tells an unchanged file from a changed one.</summary>
    public DateTime? FileModifiedUtc { get; init; }
    /// <summary>Which version of the scan wrote this record; an older record is read again instead of being trusted.</summary>
    public int AnalysisVersion { get; init; }
    /// <summary>
    /// The name of the decoder that read the picture (<see cref="IPictureDecoder.Names"/>); null for a video, a
    /// picture that could not be read, and a record from before decoders were named.
    /// </summary>
    public string? ReadBy { get; set; }
    /// <summary>Why the picture waits, where this device could not read it though it is whole (<see cref="WaitingPictureException"/>); null for every other.</summary>
    public WaitingReason? Waiting { get; set; }
    /// <summary>
    /// The names of every way there was of reading pictures (<see cref="IPictureDecoder.Names"/>) when this one, which waits,
    /// was refused by them all: once there are others it is worth trying again. Null for a picture that does not wait.
    /// </summary>
    public string? TriedBy { get; set; }
    /// <summary>
    /// Why the picture cannot be shown wherever the system lacks what reads it: it waits, or it was read while the system
    /// could, by an earlier version or before the extension went, and has not been scanned since. Null for every other,
    /// a damaged one among them.
    /// </summary>
    public WaitingReason? ShownOnlyWith => Waiting ?? (Format is "HEIC" or "HEIF" ? WaitingReason.Hevc : null);
    /// <summary>Folder the scan was started on; removed files are held beneath it.</summary>
    public string? ScanRoot { get; set; }
    /// <summary>Hash of the file's bytes: files with the same one are identical.</summary>
    public string? ContentHash { get; set; }
    /// <summary>64-bit DCT perceptual hash as 16 hex characters.</summary>
    public string? PerceptualHash { get; set; }
    /// <summary>Small normalized copy of the picture, compared directly to confirm a perceptual-hash match.</summary>
    public byte[]? Signature { get; set; }
    /// <summary>Width in pixels as displayed (orientation applied).</summary>
    public int Width { get; set; }
    /// <summary>Height in pixels as displayed (orientation applied).</summary>
    public int Height { get; set; }
    /// <summary>The picture's format as its decoder names it ("JPEG", "HEIC"); null for a video or a file that could not be decoded. One that waits is "HEIC", as its first bytes say.</summary>
    public string? Format { get; set; }
    /// <summary>Whether it is an HDR photo (PQ or HLG): of two copies as large, it holds more of the light the camera saw.</summary>
    public bool IsHdr { get; set; }
    /// <summary>Encoder quality (1-100) when the format records one (JPEG).</summary>
    public int? EncodedQuality { get; set; }
    /// <summary>Identifier an iPhone writes into both halves of a Live Photo: the picture and its short video.</summary>
    public string? LivePhotoId { get; set; }
    /// <summary>Playing time, for videos.</summary>
    public double? DurationSeconds { get; set; }
    /// <summary>When the picture or video was taken, as the file records it.</summary>
    public DateTime? TakenOn { get; set; }
    /// <summary>The camera or phone that took it, as the file records it.</summary>
    public string? CameraModel { get; set; }
    /// <summary>What an iPhone or iPad wrote of the capture, for telling a HEIC that waits and its JPEG as one; null for a picture from anything else, and a video.</summary>
    public CaptureDetails? Details { get; set; }
    /// <summary>Where it was taken: degrees north, negative for south.</summary>
    public double? Latitude { get; set; }
    /// <summary>Where it was taken: degrees east, negative for west.</summary>
    public double? Longitude { get; set; }
    /// <summary>Which of the scanned folders the file is in.</summary>
    public PhotoSet Set { get; set; }
    /// <summary>The person marked it to keep, so no bulk removal takes it.</summary>
    public bool IsKept { get; set; }
    /// <summary>How sharp the picture is (<see cref="ImageFingerprint.Sharpness"/>); null for a video, or a picture not measured yet.</summary>
    public double? Sharpness { get; set; }
    /// <summary>A picture of the screen, as the phone marks it, or as its name or folder says.</summary>
    public bool IsScreenshot { get; set; }
    /// <summary>The burst the shot belongs to, as an iPhone marks it; null when the phone says of none, as elsewhere bursts are told by time.</summary>
    public string? BurstId { get; set; }

    /// <summary>What is in the picture, as a phone's own labelling names it in lower case; null where nothing labelled it, empty where it found nothing.</summary>
    public string[]? Labels { get; set; }
    /// <summary>Width times height: the larger copy of a shot is the better one to keep.</summary>
    public long PixelCount => (long)Width * Height;
    /// <summary>Whether the file is a video, by its extension.</summary>
    public bool IsVideo => MediaFiles.IsVideo(FileName);

    /// <summary>
    /// Whether two pictures were read and measured the same way. No two decoders give a file quite the same pixels, so only
    /// then can the two be compared by them (docs/adr/0002).
    /// </summary>
    public bool ReadAlike(Photo other) => AnalysisVersion == other.AnalysisVersion && ReadBy == other.ReadBy;

    /// <summary>
    /// Takes what was measured of a file with the very same bytes (<see cref="ContentHash"/>) in place of decoding this one,
    /// with the name of the decoder that read it. Its record must be of this one's <see cref="AnalysisVersion"/>. What is the
    /// file's own (its name, its folder, the person's keep mark) stays.
    /// </summary>
    public void TakeMeasuresOf(Photo identical)
    {
        ReadBy = identical.ReadBy;
        PerceptualHash = identical.PerceptualHash;
        Signature = identical.Signature;
        Width = identical.Width;
        Height = identical.Height;
        Format = identical.Format;
        IsHdr = identical.IsHdr;
        EncodedQuality = identical.EncodedQuality;
        Sharpness = identical.Sharpness;
        Labels = identical.Labels;
    }

    /// <summary>A record of its own with the same details, so that changing one leaves the other as it was. Its signature and labels are shared: they are only ever replaced whole.</summary>
    public Photo Copy()
    {
        var copy = (Photo)MemberwiseClone();
        copy._categories = [.. _categories];
        return copy;
    }

    /// <summary>The same photo, recorded at the path its file was moved to.</summary>
    public Photo MovedTo(string newPath)
    {
        var moved = new Photo
        {
            Id = Id,
            SourcePath = newPath,
            FileName = Path.GetFileName(newPath),
            FileSizeBytes = FileSizeBytes,
            FileModifiedUtc = FileModifiedUtc,
            AnalysisVersion = AnalysisVersion,
            ReadBy = ReadBy,
            Waiting = Waiting,
            TriedBy = TriedBy,
            ScanRoot = ScanRoot,
            ContentHash = ContentHash,
            PerceptualHash = PerceptualHash,
            Signature = Signature,
            Width = Width,
            Height = Height,
            Format = Format,
            IsHdr = IsHdr,
            EncodedQuality = EncodedQuality,
            LivePhotoId = LivePhotoId,
            DurationSeconds = DurationSeconds,
            TakenOn = TakenOn,
            CameraModel = CameraModel,
            Details = Details,
            Latitude = Latitude,
            Longitude = Longitude,
            Set = Set,
            IsKept = IsKept,
            Sharpness = Sharpness,
            IsScreenshot = IsScreenshot,
            BurstId = BurstId,
            Labels = Labels,
        };
        moved.LoadCategories(_categories);
        return moved;
    }

    /// <summary>Words that describe the photo, each once whatever its case.</summary>
    public IReadOnlyCollection<string> Categories => _categories.AsReadOnly();
    private List<string> _categories = new();

    /// <summary>Adds a word that describes the photo, unless it is blank or already there.</summary>
    public void AddCategory(string category)
    {
        if (!string.IsNullOrWhiteSpace(category) && !_categories.Contains(category, StringComparer.OrdinalIgnoreCase))
            _categories.Add(category);
    }

    /// <summary>Puts back the words a stored record had, in place of any it has now.</summary>
    public void LoadCategories(IEnumerable<string> categories)
    {
        _categories.Clear();
        _categories.AddRange(categories);
    }
}
