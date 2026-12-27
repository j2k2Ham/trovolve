using Trovolve.Domain.Imaging;

namespace Trovolve.Infrastructure.Imaging;

/// <summary>
/// The colour profile (ICC) a JPEG carries, read from the file itself: iOS leaves Apple's own sharing profiles out of
/// some JPEGs that have one, and says their colours are standard ones.
/// </summary>
public static class JpegProfile
{
    // What a part of a profile begins with, before its number and how many there are (the ICC's own way of putting one in a JPEG).
    private static ReadOnlySpan<byte> Name => "ICC_PROFILE\0"u8;

    /// <summary>The profile, put together from its parts; null when the bytes are no JPEG, or have none or only some of one.</summary>
    /// <param name="jpeg">The file's bytes.</param>
    public static byte[]? Of(ReadOnlySpan<byte> jpeg) => Read(jpeg, [], out _);

    /// <summary>
    /// The JPEG without its profile, its picture untouched, for Trovolve to convert the colours itself; null when it has none
    /// Trovolve can convert these colours by, and is to be left to the system as it is.
    /// </summary>
    /// <param name="jpeg">The file's bytes.</param>
    /// <param name="own">The conversion from the profile that was in it.</param>
    public static byte[]? TakenOut(byte[] jpeg, out ColourConversion? own)
    {
        var where = new List<Range>();
        own = Read(jpeg, where, out var channels) is { } profile ? ColourConversion.From(profile) : null;
        // A profile of another kind of colours than the picture's says nothing of them: a printer's four inks, which the
        // system turns to red, green and blue first, or a grey one on a picture with colours.
        if (own is null || channels != 1 && (channels != 3 || own.IsGrey))
        {
            own = null;
            return null;
        }
        var rest = new List<byte>(jpeg.Length);
        var from = 0;
        foreach (var part in where)
        {
            rest.AddRange(jpeg.AsSpan(from..part.Start));
            from = part.End.Value;
        }
        rest.AddRange(jpeg.AsSpan(from));
        return [.. rest];
    }

    // The profile, where in the file each of its parts is, and how many numbers the picture has for each pixel (0 where it does not say).
    private static byte[]? Read(ReadOnlySpan<byte> jpeg, List<Range> where, out int channels)
    {
        channels = 0;
        if (jpeg.Length < 2 || jpeg[0] != 0xFF || jpeg[1] != 0xD8) return null;
        byte[]?[]? parts = null;
        // Up to the start of the picture's data (0xDA), after which there is none.
        for (var at = 2; at + 4 <= jpeg.Length && jpeg[at] == 0xFF && jpeg[at + 1] != 0xDA;)
        {
            // A marker may have any number of these before it, only to fill room.
            if (jpeg[at + 1] == 0xFF)
            {
                at++;
                continue;
            }
            var length = jpeg[at + 2] << 8 | jpeg[at + 3];
            if (length < 2 || at + 2 + length > jpeg.Length) return null;
            var segment = jpeg.Slice(at + 4, length - 2);
            // What begins the picture itself, in any of JPEG's ways of coding one; the three left out are tables and the like.
            if ((jpeg[at + 1] & 0xF0) == 0xC0 && jpeg[at + 1] is not (0xC4 or 0xC8 or 0xCC) && segment.Length > 5) channels = segment[5];
            if (jpeg[at + 1] == 0xE2 && segment.Length >= Name.Length + 2 && segment.StartsWith(Name))
            {
                int number = segment[Name.Length], count = segment[Name.Length + 1];
                parts ??= new byte[]?[count];
                if (count != parts.Length || number < 1 || number > count || parts[number - 1] is not null) return null;
                parts[number - 1] = segment[(Name.Length + 2)..].ToArray();
                where.Add(at..(at + 2 + length));
            }
            at += 2 + length;
        }
        return parts is null || parts.Contains(null) ? null : [.. parts.SelectMany(p => p!)];
    }
}
