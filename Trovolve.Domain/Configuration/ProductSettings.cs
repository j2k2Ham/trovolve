using Trovolve.Domain.Entities;

namespace Trovolve.Domain.Configuration;

/// <summary>
/// How the product is set up for everyone: settings the person cannot change, set by those who make Trovolve in
/// product.json (Jamie, 2026-12-22); <see cref="IProductSettingsSource"/> lets them come from a configuration service later.
/// </summary>
/// <param name="FreeRemovalsPerDay">How many photos and videos the free plan removes each day.</param>
/// <param name="FreeBackupsPerDay">How many photos and videos the free plan backs up each day, a Live Photo as one, each counted once a day.</param>
/// <param name="TrialReminderDays">How many days before a free trial ends its reminder comes.</param>
/// <param name="MonthlyReminderDays">How many days before a monthly plan, Pro or Family, renews its reminder comes.</param>
/// <param name="YearlyReminderDays">How many days before a yearly plan, Pro or Family, renews its reminder comes.</param>
/// <param name="FreeSwipeSetSize">How many photos and videos a day's set to swipe holds, at most, on the free plan.</param>
/// <param name="ProSwipeSetSize">How many it holds on a free trial, Pro or Family.</param>
public sealed record ProductSettings(int FreeRemovalsPerDay, int FreeBackupsPerDay, int TrialReminderDays, int MonthlyReminderDays, int YearlyReminderDays, int FreeSwipeSetSize, int ProSwipeSetSize)
{
    /// <summary>How long a photo swiped stays, saying what was chosen, before the next one shows, in seconds.</summary>
    public double SwipeNextSeconds { get; init; } = 2;

    /// <summary>How long each card of Year in review shows before the next, in seconds.</summary>
    public double YearCardSeconds { get; init; } = 7;

    /// <summary>How long a finger rests on a photo in Library before its menu opens, in seconds.</summary>
    public double HoldSeconds { get; init; } = 2;

    /// <summary>What each plan is listed at, in US dollars, while the store has not said its own prices.</summary>
    public PlanPrices Prices { get; init; } = new(2.99m, 29.99m, 3.99m, 39.99m);

    /// <summary>The closer map Trovolve hosts, drawn past the built-in map's own zoom; none while only the built-in map is used.</summary>
    public MapDetail? MapDetail { get; init; }

    /// <summary>How many days before a plan paid by <paramref name="kind"/> renews its reminder comes.</summary>
    public int RenewalReminderDays(PlanKind kind) => kind.PaidMonthly() ? MonthlyReminderDays : YearlyReminderDays;
}

/// <summary>
/// What the plans are listed at, in US dollars (Jamie, 2026-12-23). What a person pays is the price set in the App Store
/// and Google Play, which these are to match; once the store answers, its own price shows in place of these.
/// </summary>
/// <param name="ProMonthly">Pro, paid every month.</param>
/// <param name="ProYearly">Pro, paid every year.</param>
/// <param name="FamilyMonthly">Family, paid every month.</param>
/// <param name="FamilyYearly">Family, paid every year.</param>
public sealed record PlanPrices(decimal ProMonthly, decimal ProYearly, decimal FamilyMonthly, decimal FamilyYearly)
{
    /// <summary>Every plan with its price, in the order they are offered.</summary>
    public IReadOnlyList<(PlanKind Kind, decimal Price)> Listed =>
        [(PlanKind.Yearly, ProYearly), (PlanKind.Monthly, ProMonthly), (PlanKind.Family, FamilyYearly), (PlanKind.FamilyMonthly, FamilyMonthly)];
}

/// <summary>
/// A map file with closer zooms than the built-in one has, hosted by those who make Trovolve. The device asks its server
/// for the part of the map looked at, so the privacy policy must say so before one is set.
/// </summary>
/// <param name="Url">Where the file (PMTiles) is: an https address whose server answers a part of a file and any page.</param>
/// <param name="Zoom">How far in it goes, 7 to 15.</param>
public sealed record MapDetail(string Url, int Zoom)
{
    /// <summary>How far in the built-in map goes.</summary>
    public const int BuiltInZoom = 6;
    /// <summary>How far in any map file goes.</summary>
    public const int DeepestZoom = 15;
}

/// <summary>Where the product's settings come from: product.json, or a configuration service such as AWS AppConfig or Azure App Configuration.</summary>
public interface IProductSettingsSource
{
    /// <summary>The settings as they are now.</summary>
    ValueTask<ProductSettings> GetAsync(CancellationToken ct);
}
