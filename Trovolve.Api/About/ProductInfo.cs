using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using Trovolve.Domain.Configuration;

namespace Trovolve.Api.About;

/// <summary>Who makes Trovolve and how to reach them: product.json, at the root of the repository, built in.</summary>
/// <param name="Name">What the product is called.</param>
/// <param name="Publisher">Who makes it.</param>
/// <param name="Copyright">The copyright line.</param>
/// <param name="SupportEmail">Where to write for help; null until set.</param>
/// <param name="Website">The product's web site; null until set.</param>
/// <param name="PrivacyPolicyUrl">Where the privacy policy is published; null until set.</param>
/// <param name="TermsUrl">Where the terms of use are published; null until set.</param>
/// <param name="SupportUrl">Where the support page is published; null until set.</param>
/// <param name="GoverningLaw">The place whose law the terms are under; null until set.</param>
/// <param name="DownloadUrl">Where Trovolve for Mac and PC is downloaded from, which the phones point to; null until the web site has it.</param>
public sealed record ProductInfo(string Name, string Publisher, string Copyright, string? SupportEmail, string? Website,
    string? PrivacyPolicyUrl, string? TermsUrl, string? SupportUrl, string? GoverningLaw, string? DownloadUrl)
{
    /// <summary>How many phones and tablets an account may be signed in on at once; computers do not count (Jamie, 2026-12-24). The accounts server holds to it.</summary>
    public int DevicesPerAccount { get; init; }

    /// <summary>product.json as it was built into this program.</summary>
    public static ProductInfo Bundled { get; } = Read(Bundle.Open("product.json"));

    /// <summary>product.json; a value left blank there is not set yet.</summary>
    /// <exception cref="InvalidDataException">The name, the publisher, the copyright line or the number of devices is missing.</exception>
    public static ProductInfo Read(Stream json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        string? Given(string name) => root.TryGetProperty(name, out var value) && !string.IsNullOrWhiteSpace(value.GetString()) ? value.GetString()!.Trim() : null;
        string Needed(string name) => Given(name) ?? throw new InvalidDataException($"product.json has no {name}.");
        return new ProductInfo(Needed("name"), Needed("publisher"), Needed("copyright"), Given("supportEmail"), Given("website"),
            Given("privacyPolicyUrl"), Given("termsUrl"), Given("supportUrl"), Given("governingLaw"), Given("downloadUrl"))
        {
            DevicesPerAccount = root.TryGetProperty("devicesPerAccount", out var devices) && devices.ValueKind == JsonValueKind.Number && devices.TryGetInt32(out var count) && count >= 1
                ? count : throw new InvalidDataException("product.json has no devicesPerAccount: a whole number of phones and tablets, one or more."),
        };
    }
}

/// <summary>The free plan's limits, the reminders, the page's timings and the plans' prices in product.json, set by those who make Trovolve (Jamie, 2026-12-22).</summary>
public static class ProductLimits
{
    /// <summary>The limits in product.json as it was built into this program.</summary>
    public static ProductSettings Bundled { get; } = Read(Bundle.Open("product.json"));

    /// <summary>
    /// The limits in product.json, each a whole number of photos and videos a day, and how many days before a trial ends
    /// its reminder comes; none below one; how long the page waits in three places, in seconds; what each plan is listed at,
    /// in US dollars; and the closer map Trovolve hosts, if any.
    /// </summary>
    /// <exception cref="InvalidDataException">One is missing, not a whole number of one or more, too short a time, not a price, or a map that cannot be used.</exception>
    public static ProductSettings Read(Stream json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        int Whole(string name, string of) => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var n) && n >= 1
            ? n : throw new InvalidDataException($"product.json has no {name}: a whole number of {of}, one or more.");
        double Seconds(string name, double least) => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.GetDouble() >= least
            ? value.GetDouble() : throw new InvalidDataException($"product.json has no {name}: a number of seconds, {least.ToString(CultureInfo.InvariantCulture)} or more.");
        decimal Price(string name) => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var price) && price > 0 && decimal.Round(price, 2) == price
            ? price : throw new InvalidDataException($"product.json has no {name}: a price in US dollars and cents, above nothing.");
        // Blank, as it is until a closer map is hosted, the built-in map is all there is, whatever zoom waits beside it.
        MapDetail? Detail() => !root.TryGetProperty("mapDetailUrl", out var given) || string.IsNullOrWhiteSpace(given.GetString()) ? null
            : Uri.TryCreate(given.GetString()!.Trim(), UriKind.Absolute, out var url) && url.Scheme == Uri.UriSchemeHttps
                && root.TryGetProperty("mapDetailZoom", out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var zoom)
                && zoom is > MapDetail.BuiltInZoom and <= MapDetail.DeepestZoom
            ? new MapDetail(url.AbsoluteUri, zoom)
            : throw new InvalidDataException($"product.json has a mapDetailUrl that cannot be used: it is an https address, with mapDetailZoom a whole number from {MapDetail.BuiltInZoom + 1} to {MapDetail.DeepestZoom}.");
        return new ProductSettings(Whole("freeRemovalsPerDay", "photos and videos a day"), Whole("freeBackupsPerDay", "photos and videos a day"),
            Whole("trialReminderDays", "days before a trial ends"),
            Whole("monthlyReminderDays", "days before the monthly plan renews"),
            Whole("yearlyReminderDays", "days before a yearly plan renews"),
            Whole("freeSwipeSetSize", "photos and videos in a day's set to swipe on the free plan"),
            Whole("proSwipeSetSize", "photos and videos in a day's set to swipe on Pro"))
        {
            SwipeNextSeconds = Seconds("swipeNextSeconds", 0), YearCardSeconds = Seconds("yearCardSeconds", 1), HoldSeconds = Seconds("holdSeconds", 0.1),
            Prices = new PlanPrices(Price("proMonthlyPrice"), Price("proYearlyPrice"), Price("familyMonthlyPrice"), Price("familyYearlyPrice")),
            MapDetail = Detail(),
        };
    }
}

/// <summary>The files built into this assembly from the root of the repository (see Trovolve.Api.csproj).</summary>
internal static class Bundle
{
    /// <summary>A file built in, by its name in the repository's root folder.</summary>
    /// <exception cref="InvalidOperationException">The build left it out.</exception>
    [ExcludeFromCodeCoverage(Justification = "Only a build that left a file out reaches the refusal, and the tests run on a whole build.")]
    public static Stream Open(string name) =>
        typeof(Bundle).Assembly.GetManifestResourceStream($"Trovolve.About.{name}") ?? throw new InvalidOperationException($"{name} was not built into Trovolve.");
}
