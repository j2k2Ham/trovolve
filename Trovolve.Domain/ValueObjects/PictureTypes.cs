namespace Trovolve.Domain.ValueObjects;

/// <summary>
/// What an iPhone's name for a kind of picture, its type identifier ("public.heic"), is to everything else: a file's ending
/// and a MIME type.
/// </summary>
public static class PictureTypes
{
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
