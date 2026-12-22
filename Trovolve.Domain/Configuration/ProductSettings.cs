using Trovolve.Domain.Entities;

namespace Trovolve.Domain.Configuration;

/// <summary>
/// How the product is set up for everyone: settings the person cannot change, set by those who make Trovolve in
/// product.json (Jamie, 2026-12-22); <see cref="IProductSettingsSource"/> lets them come from a configuration service later.
/// </summary>
/// <param name="FreeRemovalsPerDay">How many photos and videos the free plan removes each day.</param>
/// <param name="FreeBackupsPerDay">How many photos and videos the free plan backs up each day, a Live Photo as one, each counted once however many locations it goes to.</param>
/// <param name="TrialReminderDays">How many days before a free trial ends its reminder comes.</param>
/// <param name="MonthlyReminderDays">How many days before the monthly plan renews its reminder comes.</param>
/// <param name="YearlyReminderDays">How many days before a yearly plan, Pro or Family, renews its reminder comes.</param>
/// <param name="SwipeSetSize">How many photos and videos a day's set to swipe holds, at most.</param>
public sealed record ProductSettings(int FreeRemovalsPerDay, int FreeBackupsPerDay, int TrialReminderDays, int MonthlyReminderDays, int YearlyReminderDays, int SwipeSetSize)
{
    /// <summary>How many days before a plan paid by <paramref name="kind"/> renews its reminder comes.</summary>
    public int RenewalReminderDays(PlanKind kind) => kind == PlanKind.Monthly ? MonthlyReminderDays : YearlyReminderDays;
}

/// <summary>Where the product's settings come from: product.json, or a configuration service such as AWS AppConfig or Azure App Configuration.</summary>
public interface IProductSettingsSource
{
    /// <summary>The settings as they are now.</summary>
    ValueTask<ProductSettings> GetAsync(CancellationToken ct);
}
