using System.Text.Json.Serialization;

namespace Trovolve.Contracts.About;

/// <summary>What Trovolve says about itself under About in the menu.</summary>
public sealed class AboutDto
{
    /// <summary>What the product is called.</summary>
    [JsonPropertyName("name")] public string Name { get; init; } = string.Empty;
    /// <summary>The answering program's own version: 1.2.0.57 for an ordinary build, 1.2.0 for a release.</summary>
    [JsonPropertyName("version")] public string Version { get; init; } = string.Empty;
    /// <summary>Which program is answering: "server" on a computer, "iphone" on an iPhone or iPad.</summary>
    [JsonPropertyName("program")] public string Program { get; init; } = string.Empty;
    /// <summary>Who makes it.</summary>
    [JsonPropertyName("publisher")] public string Publisher { get; init; } = string.Empty;
    /// <summary>The copyright line.</summary>
    [JsonPropertyName("copyright")] public string Copyright { get; init; } = string.Empty;
    /// <summary>Where to write for help; null until one is set in product.json.</summary>
    [JsonPropertyName("supportEmail")] public string? SupportEmail { get; init; }
    /// <summary>The product's web site; null until one is set.</summary>
    [JsonPropertyName("website")] public string? Website { get; init; }
    /// <summary>Where the privacy policy is published; null until set.</summary>
    [JsonPropertyName("privacyPolicyUrl")] public string? PrivacyPolicyUrl { get; init; }
    /// <summary>Where the terms of use are published; null until set.</summary>
    [JsonPropertyName("termsUrl")] public string? TermsUrl { get; init; }
    /// <summary>Where the support page is published; null until set.</summary>
    [JsonPropertyName("supportUrl")] public string? SupportUrl { get; init; }
    /// <summary>Where Trovolve for Mac and PC is downloaded from; null until the web site has it.</summary>
    [JsonPropertyName("downloadUrl")] public string? DownloadUrl { get; init; }
    /// <summary>How long the page keeps to things, as product.json sets them.</summary>
    [JsonPropertyName("timings")] public TimingsDto Timings { get; init; } = new();
    /// <summary>The closer map Trovolve hosts, as product.json has it; null while only the built-in map is used.</summary>
    [JsonPropertyName("mapDetail")] public MapDetailDto? MapDetail { get; init; }
}

/// <summary>A hosted map file the page draws past the built-in map's own zoom.</summary>
public sealed class MapDetailDto
{
    /// <summary>Where the file is.</summary>
    [JsonPropertyName("url")] public string Url { get; init; } = string.Empty;
    /// <summary>How far in it goes.</summary>
    [JsonPropertyName("zoom")] public int Zoom { get; init; }
}

/// <summary>How long the page keeps to things, in seconds, as product.json sets them.</summary>
public sealed class TimingsDto
{
    /// <summary>How long a photo swiped stays, saying what was chosen, before the next.</summary>
    [JsonPropertyName("swipeNextSeconds")] public double SwipeNextSeconds { get; init; }
    /// <summary>How long each card of Year in review shows before the next.</summary>
    [JsonPropertyName("yearCardSeconds")] public double YearCardSeconds { get; init; }
    /// <summary>How long a finger rests on a photo in Library before its menu opens.</summary>
    [JsonPropertyName("holdSeconds")] public double HoldSeconds { get; init; }
}
