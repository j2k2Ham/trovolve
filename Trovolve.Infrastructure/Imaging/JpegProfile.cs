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
    public static byte[]? Of(ReadOnlySpan<byte> jpeg)
    {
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
            if (jpeg[at + 1] == 0xE2 && segment.Length >= Name.Length + 2 && segment.StartsWith(Name))
            {
                int number = segment[Name.Length], count = segment[Name.Length + 1];
                parts ??= new byte[]?[count];
                if (count != parts.Length || number < 1 || number > count || parts[number - 1] is not null) return null;
                parts[number - 1] = segment[(Name.Length + 2)..].ToArray();
            }
            at += 2 + length;
        }
        return parts is null || parts.Contains(null) ? null : [.. parts.SelectMany(p => p!)];
    }
}
