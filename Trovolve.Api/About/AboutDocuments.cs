using System.Globalization;

namespace Trovolve.Api.About;

/// <summary>
/// The privacy policy, the terms of use and the support page, as the web site has them (site/pages), and each program's
/// release notes (release-notes/), with product.json's details filled in. tools/site.mjs fills the site's in the same way.
/// </summary>
internal static class AboutDocuments
{
    private static readonly Dictionary<string, string> Files = new() { ["privacy"] = "privacy-policy.md", ["terms"] = "terms-of-use.md", ["support"] = "support.md" };

    /// <summary>The document's Markdown, or null when there is no document of that name.</summary>
    /// <param name="name">privacy, terms, support, or releases.</param>
    /// <param name="product">Who makes Trovolve, filled in.</param>
    /// <param name="program">The program asking, whose own release notes are given: "server", "iphone" or "android".</param>
    public static string? Text(string name, ProductInfo product, string program)
    {
        var file = name == "releases" ? $"release-notes-{program}.md" : Files.GetValueOrDefault(name);
        if (file is null) return null;
        using var reader = new StreamReader(Bundle.Open(file));
        return Fill(reader.ReadToEnd(), product);
    }

    /// <summary>A document with product.json's details filled in; what is not set yet says so, rather than leaving a gap in a sentence.</summary>
    public static string Fill(string text, ProductInfo product) => text
        .Replace("{{name}}", product.Name)
        .Replace("{{publisher}}", product.Publisher)
        .Replace("{{supportEmail}}", product.SupportEmail ?? "(the support address is not set yet)")
        .Replace("{{governingLaw}}", product.GoverningLaw ?? "(the place whose law applies is not set yet)")
        .Replace("{{devicesPerAccount}}", product.DevicesPerAccount.ToString(CultureInfo.InvariantCulture));
}
