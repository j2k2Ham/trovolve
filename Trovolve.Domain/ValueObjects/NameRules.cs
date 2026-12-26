using System.Text.RegularExpressions;

namespace Trovolve.Domain.ValueObjects;

/// <summary>The rules for a file's name where it arrives, so that nothing already there is replaced.</summary>
public static class NameRules
{
    private static readonly Regex Numbered = new(@"^(.*) \(\d+\)$", RegexOptions.CultureInvariant | RegexOptions.Singleline);

    /// <summary>The first of "name (1).ext", "name (2).ext" and so on that nothing has yet.</summary>
    public static string NextFree(string fileName, Func<string, bool> taken)
    {
        string stem = Path.GetFileNameWithoutExtension(fileName), extension = Path.GetExtension(fileName);
        for (int n = 1; ; n++)
        {
            var name = $"{stem} ({n}){extension}";
            if (!taken(name)) return name;
        }
    }

    /// <summary>The name a numbered one was made from: "IMG_1.JPG" for "IMG_1 (2).JPG"; null for a name with no number.</summary>
    public static string? WithoutNumber(string fileName)
    {
        var numbered = Numbered.Match(Path.GetFileNameWithoutExtension(fileName));
        return numbered.Success ? numbered.Groups[1].Value + Path.GetExtension(fileName) : null;
    }

    /// <summary>Whether a name asked for can be given to the file: a plain name, with the extension the file has.</summary>
    public static bool Usable(string? wanted, string fileName)
        => !string.IsNullOrWhiteSpace(wanted) && wanted == wanted.Trim() && wanted.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
           && wanted.IndexOfAny(['<', '>', ':', '"', '|', '?', '*', '/', '\\']) < 0 && !wanted.EndsWith('.')
           && Path.GetFileNameWithoutExtension(wanted).Trim().Length > 0
           && string.Equals(Path.GetExtension(wanted), Path.GetExtension(fileName), StringComparison.OrdinalIgnoreCase);
}
