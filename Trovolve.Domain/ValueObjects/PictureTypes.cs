namespace Trovolve.Domain.ValueObjects;

/// <summary>
/// What a phone calls each kind of picture, in Trovolve's own words: an iPhone by its type identifiers
/// ("public.heic"), Android by MIME types ("image/heic").
/// </summary>
public static class PictureTypes
{
    /// <summary>A picture's format as Trovolve shows it: "HEIC"; "UNKNOWN" when the phone does not say.</summary>
    /// <param name="type">The type identifier or MIME type the phone gives.</param>
    public static string FormatOf(string? type) => type switch
    {
        null => "UNKNOWN",
        "com.compuserve.gif" => "GIF",
        _ => type[(type.LastIndexOfAny(['.', '/']) + 1)..].ToUpperInvariant(),
    };

    /// <summary>The ending a file of an iPhone's type has, ".HEIC"; a type not listed is taken for a JPEG.</summary>
    /// <param name="type">The type identifier.</param>
    public static string ExtensionOf(string type) => type switch
    {
        "public.heic" => ".HEIC",
        "public.heif" => ".HEIF",
        "public.png" => ".PNG",
        "public.tiff" => ".TIF",
        "com.compuserve.gif" => ".GIF",
        _ => ".JPG",
    };

    /// <summary>The MIME type of an iPhone's type, "image/heic"; a type not listed is taken for a JPEG.</summary>
    /// <param name="type">The type identifier.</param>
    public static string MimeOf(string type) => type switch
    {
        "public.heic" => "image/heic",
        "public.heif" => "image/heif",
        "public.png" => "image/png",
        "public.tiff" => "image/tiff",
        "com.compuserve.gif" => "image/gif",
        _ => "image/jpeg",
    };
}
