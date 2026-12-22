using Trovolve.Domain.Configuration;
using Trovolve.Domain.Repositories;

namespace Trovolve.Application.Plans;

/// <summary>How many photos and videos today's plan backs up.</summary>
/// <param name="PerDay">How many the free plan backs up each day.</param>
/// <param name="Today">The photos and videos backed up today, by their keys.</param>
/// <param name="Unlimited">The plan is Pro, which has no limit.</param>
public sealed record BackupAllowance(int PerDay, IReadOnlySet<string> Today, bool Unlimited)
{
    /// <summary>How many more can be backed up today; null when there is no limit.</summary>
    public int? Left => Unlimited ? null : Math.Max(0, PerDay - Today.Count);

    /// <summary>
    /// Which of these photos and videos, each by its own key and in the order given, may be backed up now: every one on Pro;
    /// on the free plan those already backed up today, which may go to another location without counting again, and then
    /// new ones while any are left.
    /// </summary>
    public IReadOnlySet<string> Allowed(IEnumerable<string> keys)
    {
        var allowed = new HashSet<string>(StringComparer.Ordinal);
        var left = Left ?? 0;
        foreach (var key in keys)
        {
            if (Unlimited || Today.Contains(key)) allowed.Add(key);
            else if (left > 0)
            {
                allowed.Add(key);
                left--;
            }
        }
        return allowed;
    }
}

/// <summary>
/// The free plan's limit on backups each day (Jamie, 2026-12-22): photos and videos, a Live Photo as one, each counted
/// once however many locations it goes to that day. What is over the limit waits for the next day, or for Pro. The count
/// starts again at local midnight.
/// </summary>
/// <param name="store">Where what was backed up today is kept.</param>
/// <param name="settings">The product's settings, which set the limit.</param>
/// <param name="subscription">The plan, as Pro has no limit.</param>
/// <param name="time">The clock whose local date a backup is kept under.</param>
public sealed class DailyBackups(IPlanStore store, IProductSettingsSource settings, Subscription subscription, TimeProvider time)
{
    private DateOnly Today => DateOnly.FromDateTime(time.GetLocalNow().DateTime);

    /// <summary>What is left to back up today.</summary>
    public async Task<BackupAllowance> TodayAsync(CancellationToken ct)
    {
        var perDay = (await settings.GetAsync(ct)).FreeBackupsPerDay;
        var unlimited = (await subscription.CurrentAsync(ct)).Pro;
        return new BackupAllowance(perDay, await store.BackedUpOnAsync(Today, ct), unlimited);
    }

    /// <summary>Counts a photo or video backed up just now, by its key; Pro's are not counted, so that a plan ending mid-day leaves the day's free ones whole.</summary>
    /// <param name="key">What it is known by on every location: its checksum.</param>
    /// <param name="allowance">The allowance it was backed up under.</param>
    /// <param name="ct">Stops it before it is counted.</param>
    public Task RecordAsync(string key, BackupAllowance allowance, CancellationToken ct)
        => allowance.Unlimited || allowance.Today.Contains(key) ? Task.CompletedTask : store.AddBackedUpAsync(Today, [key], ct);
}
