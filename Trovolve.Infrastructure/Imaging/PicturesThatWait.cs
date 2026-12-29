using Trovolve.Domain.Imaging;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Infrastructure.Imaging;

/// <summary>
/// Why a picture that nothing on a phone could read waits, rather than counting as unreadable (docs/adr/0003): its format, or
/// the way it is saved, is one the phone does not read. A damaged picture never does.
/// </summary>
public static class PicturesThatWait
{
    /// <summary>On Android, whose versions and makers each read their own set of HEIF photos, and none of which reads TIFF.</summary>
    /// <param name="picture">The picture's bytes, which nothing could read.</param>
    /// <param name="format">What it is.</param>
    /// <returns>Null for one that is damaged, or of a format every Android reads.</returns>
    public static WaitingReason? OnAndroid(byte[] picture, PictureFormat format)
        => format == PictureFormat.Tiff ? WaitingReason.Tiff : format == PictureFormat.Heic ? OfHeif(picture) : null;

    /// <summary>On an iPhone or iPad, which reads TIFF and every HEIF photo saved as phones save them: one of those it refuses is damaged.</summary>
    /// <param name="picture">The picture's bytes, which iOS could not read.</param>
    /// <param name="format">What it is.</param>
    /// <returns>Null for one that is damaged, or of a format iOS reads.</returns>
    public static WaitingReason? OnAnIPhone(byte[] picture, PictureFormat format)
        => format == PictureFormat.Heic && !HeifFile.IsAsPhonesSave(picture) ? OfHeif(picture) : null;

    private static WaitingReason? OfHeif(byte[] picture)
        => HeifFile.IsDamaged(picture) ? null : HeifFile.IsHdr(picture) ? WaitingReason.Hdr : WaitingReason.Camera;
}
