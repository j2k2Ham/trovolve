using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Desktop.Imaging;

/// <summary>
/// What Windows needs from the Microsoft Store to read a kind of picture it cannot, said as the person would do it. A HEIC
/// that Trovolve leaves to Windows needs HEIF Image Extensions, which read the file; WebP and AVIF have extensions of their
/// own. HEVC Video Extensions, which every HEIC needs, are not among them: a HEIC waits for those (<see cref="IHevcDecoder.Missing"/>).
/// </summary>
public static class WindowsExtensions
{
    /// <summary>What to install, or null when nothing missing explains why a picture could not be read.</summary>
    /// <param name="format">What the picture is.</param>
    /// <param name="readerFound">Whether Windows has a reader for that kind of file at all.</param>
    public static string? Missing(PictureFormat format, bool readerFound) => readerFound ? null : format switch
    {
        PictureFormat.Heic => "Install HEIF Image Extensions from the Microsoft Store to read this kind of HEIC picture.",
        PictureFormat.WebP => "Install Webp Image Extensions from the Microsoft Store to read WebP pictures.",
        PictureFormat.Avif => "Install AV1 Video Extension from the Microsoft Store to read AVIF pictures.",
        _ => null,
    };
}
