using System.Buffers.Binary;

namespace Trovolve.Desktop.Imaging;

/// <summary>
/// Whether a PNG carries a colour profile. Windows makes one up for a PNG that only names a number for its brightness
/// (gAMA), which every other decoder leaves alone, and does not say that it did.
/// </summary>
public static class PngProfile
{
    // Eight bytes that say it is a PNG, then its parts: each a length, a name of four letters, its content and a checksum.
    private const int Start = 8, Name = 4, Content = 8, Checksum = 4;

    /// <summary>Whether one of the parts before the picture itself is a profile, as a PNG has to have it.</summary>
    public static bool IsCarried(ReadOnlySpan<byte> png)
    {
        long at = Start;
        while (at + Content <= png.Length)
        {
            var part = png[(int)at..];
            var name = part[Name..Content];
            if (name.SequenceEqual("iCCP"u8)) return true;
            if (name.SequenceEqual("IDAT"u8)) return false;
            at += Content + Checksum + (long)BinaryPrimitives.ReadUInt32BigEndian(part);
        }
        return false;
    }
}
