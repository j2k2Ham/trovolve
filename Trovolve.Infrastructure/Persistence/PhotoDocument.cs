using Trovolve.Domain.Entities;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Infrastructure.Persistence;

/// <summary>A scan's record of one file as the database holds it.</summary>
internal sealed class PhotoDocument
{
    /// <summary>The record's id.</summary>
    public Guid Id { get; set; }
    /// <summary>The file's full path.</summary>
    public string SourcePath { get; set; } = default!;
    /// <summary>The key two spellings of the path share, by which a file has one record.</summary>
    public string PathKey { get; set; } = default!;
    /// <summary>The file's name.</summary>
    public string FileName { get; set; } = default!;
    /// <summary>The file's size when it was scanned.</summary>
    public long FileSizeBytes { get; set; }
    // Times are stored as ticks: LiteDB rounds DateTime to milliseconds and returns it as local time.
    /// <summary>When the file had last changed when it was scanned.</summary>
    public long? FileModifiedUtcTicks { get; set; }
    /// <summary>Which version of the scan wrote the record.</summary>
    public int AnalysisVersion { get; set; }
    /// <summary>The name of the decoder that read the picture.</summary>
    public string? ReadBy { get; set; }
    /// <summary>Why the picture waits, by its number; null for one that does not.</summary>
    public int? Waiting { get; set; }
    /// <summary>The names of the ways of reading pictures that refused one that waits.</summary>
    public string? TriedBy { get; set; }
    /// <summary>The folder the scan was started on.</summary>
    public string? ScanRoot { get; set; }
    /// <summary>The hash of the file's bytes.</summary>
    public string? ContentHash { get; set; }
    /// <summary>The perceptual hash, as 16 hex characters.</summary>
    public string? PerceptualHash { get; set; }
    /// <summary>The picture reduced to a small grid of colours.</summary>
    public byte[]? Signature { get; set; }
    /// <summary>Width in pixels as displayed.</summary>
    public int Width { get; set; }
    /// <summary>Height in pixels as displayed.</summary>
    public int Height { get; set; }
    /// <summary>The format as the decoder named it.</summary>
    public string? Format { get; set; }
    /// <summary>Whether it is an HDR photo.</summary>
    public bool IsHdr { get; set; }
    /// <summary>JPEG quality, where the format records one.</summary>
    public int? EncodedQuality { get; set; }
    /// <summary>The Live Photo identifier it carries.</summary>
    public string? LivePhotoId { get; set; }
    /// <summary>Playing time, for a video.</summary>
    public double? DurationSeconds { get; set; }
    /// <summary>When it was taken, as wall-clock ticks with no zone.</summary>
    public long? TakenOnTicks { get; set; }
    /// <summary>The camera or phone that took it.</summary>
    public string? CameraModel { get; set; }
    /// <summary>What an iPhone wrote of the capture; null for a picture from anything else.</summary>
    public CaptureDocument? Details { get; set; }
    /// <summary>Where it was taken: degrees north.</summary>
    public double? Latitude { get; set; }
    /// <summary>Where it was taken: degrees east.</summary>
    public double? Longitude { get; set; }
    /// <summary>Which of the scanned folders it is in.</summary>
    public int Set { get; set; }
    /// <summary>Words that describe it.</summary>
    public List<string> Categories { get; set; } = new();
    /// <summary>The person marked it to keep.</summary>
    public bool IsKept { get; set; }
    /// <summary>How sharp the picture is; null for a video or one not measured.</summary>
    public double? Sharpness { get; set; }
    /// <summary>A picture of the screen.</summary>
    public bool IsScreenshot { get; set; }
    /// <summary>The burst it belongs to, as an iPhone marks it.</summary>
    public string? BurstId { get; set; }
    /// <summary>What is in the picture, as a phone's labelling names it.</summary>
    public string[]? Labels { get; set; }

    /// <summary>The record as the database holds it.</summary>
    public static PhotoDocument From(Photo p) => new()
    {
        Id = p.Id.Value,
        SourcePath = p.SourcePath,
        PathKey = PhotoPath.Key(p.SourcePath),
        FileName = p.FileName,
        FileSizeBytes = p.FileSizeBytes,
        FileModifiedUtcTicks = p.FileModifiedUtc?.Ticks,
        AnalysisVersion = p.AnalysisVersion,
        ReadBy = p.ReadBy,
        Waiting = (int?)p.Waiting,
        TriedBy = p.TriedBy,
        ScanRoot = p.ScanRoot,
        ContentHash = p.ContentHash,
        PerceptualHash = p.PerceptualHash,
        Signature = p.Signature,
        Width = p.Width,
        Height = p.Height,
        Format = p.Format,
        IsHdr = p.IsHdr,
        EncodedQuality = p.EncodedQuality,
        LivePhotoId = p.LivePhotoId,
        DurationSeconds = p.DurationSeconds,
        TakenOnTicks = p.TakenOn?.Ticks,
        CameraModel = p.CameraModel,
        Details = p.Details is { } d ? CaptureDocument.From(d) : null,
        Latitude = p.Latitude,
        Longitude = p.Longitude,
        Set = (int)p.Set,
        Categories = p.Categories.ToList(),
        IsKept = p.IsKept,
        Sharpness = p.Sharpness,
        IsScreenshot = p.IsScreenshot,
        BurstId = p.BurstId,
        Labels = p.Labels,
    };

    /// <summary>The record as the rest of Trovolve knows it.</summary>
    public Photo ToEntity()
    {
        var entity = new Photo
        {
            Id = new PhotoId(Id),
            SourcePath = SourcePath,
            FileName = FileName,
            FileSizeBytes = FileSizeBytes,
            FileModifiedUtc = FileModifiedUtcTicks is { } m ? new DateTime(m, DateTimeKind.Utc) : null,
            AnalysisVersion = AnalysisVersion,
            ReadBy = ReadBy,
            Waiting = (WaitingReason?)Waiting,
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
            // Capture time is the wall-clock time where the picture was taken, so it carries no zone.
            TakenOn = TakenOnTicks is { } t ? new DateTime(t, DateTimeKind.Unspecified) : null,
            CameraModel = CameraModel,
            Details = Details?.ToValue(),
            Latitude = Latitude,
            Longitude = Longitude,
            Set = (PhotoSet)Set,
            IsKept = IsKept,
            Sharpness = Sharpness,
            IsScreenshot = IsScreenshot,
            BurstId = BurstId,
            Labels = Labels,
        };
        entity.LoadCategories(Categories);
        return entity;
    }
}

/// <summary>What an iPhone wrote of a capture, as the database holds it with the photo's record.</summary>
internal sealed class CaptureDocument
{
    /// <summary>The capture's own identifier.</summary>
    public string? PhotoIdentifier { get; set; }
    /// <summary>Apple's flags.</summary>
    public int? SceneFlags { get; set; }
    /// <summary>EXIF's word on how the picture was made.</summary>
    public int? CustomRendered { get; set; }
    /// <summary>Tells apart what Apple's own record says of the picture.</summary>
    public string? EditRecord { get; set; }
    /// <summary>How the picture is turned to be shown.</summary>
    public int? Orientation { get; set; }
    /// <summary>Width as EXIF records it.</summary>
    public int? Width { get; set; }
    /// <summary>Height as EXIF records it.</summary>
    public int? Height { get; set; }
    /// <summary>What wrote the file last.</summary>
    public string? Software { get; set; }

    /// <summary>The details as the database holds them.</summary>
    public static CaptureDocument From(CaptureDetails d) => new()
    {
        PhotoIdentifier = d.PhotoIdentifier,
        SceneFlags = d.SceneFlags,
        CustomRendered = d.CustomRendered,
        EditRecord = d.EditRecord,
        Orientation = d.Orientation,
        Width = d.Width,
        Height = d.Height,
        Software = d.Software,
    };

    /// <summary>The details as the rest of Trovolve knows them.</summary>
    public CaptureDetails ToValue() => new(PhotoIdentifier, SceneFlags, CustomRendered, EditRecord, Orientation, Width, Height, Software);
}
