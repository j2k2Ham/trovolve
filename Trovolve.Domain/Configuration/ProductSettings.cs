using Trovolve.Domain.Entities;

namespace Trovolve.Domain.Configuration;

/// <summary>
/// How the product is set up for everyone: settings the person cannot change, set by those who make Trovolve in
/// product.json (Jamie, 2026-12-22); <see cref="IProductSettingsSource"/> lets them come from a configuration service later.
/// </summary>
/// <param name="FreeRemovalsPerDay">How many photos and videos the free plan removes each day.</param>
/// <param name="FreeBackupsPerDay">How many photos and videos the free plan backs up each day, a Live Photo as one, each counted once a day.</param>
/// <param name="TrialReminderDays">How many days before a free trial ends its reminder comes.</param>
/// <param name="MonthlyReminderDays">How many days before the monthly plan renews its reminder comes.</param>
/// <param name="YearlyReminderDays">How many days before a yearly plan, Pro or Family, renews its reminder comes.</param>
/// <param name="FreeSwipeSetSize">How many photos and videos a day's set to swipe holds, at most, on the free plan.</param>
/// <param name="ProSwipeSetSize">How many it holds on a free trial, Pro or Family.</param>
public sealed record ProductSettings(int FreeRemovalsPerDay, int FreeBackupsPerDay, int TrialReminderDays, int MonthlyReminderDays, int YearlyReminderDays, int FreeSwipeSetSize, int ProSwipeSetSize)
{
    /// <summary>How long a photo swiped stays, saying what was chosen, before the next one shows, in seconds.</summary>
    public double SwipeNextSeconds { get; init; } = 3;

    /// <summary>How long each card of Year in review shows before the next, in seconds.</summary>
    public double YearCardSeconds { get; init; } = 7;

    /// <summary>How long a finger rests on a photo in Library before its menu opens, in seconds.</summary>
    public double HoldSeconds { get; init; } = 2;

    /// <summary>How many days before a plan paid by <paramref name="kind"/> renews its reminder comes.</summary>
    public int RenewalReminderDays(PlanKind kind) => kind == PlanKind.Monthly ? MonthlyReminderDays : YearlyReminderDays;
}

/// <summary>Where the product's settings come from: product.json, or a configuration service such as AWS AppConfig or Azure App Configuration.</summary>
public interface IProductSettingsSource
{
    /// <summary>The settings as they are now.</summary>
    ValueTask<ProductSettings> GetAsync(CancellationToken ct);
}
