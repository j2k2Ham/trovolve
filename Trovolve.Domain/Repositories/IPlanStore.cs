using Trovolve.Domain.Entities;

namespace Trovolve.Domain.Repositories;

/// <summary>
/// What this device keeps of the plan: how many photos it has removed each day, a plan a paired phone shared with it, its account's plan,
/// and the day the person accepted the terms of use.
/// </summary>
public interface IPlanStore
{
    /// <summary>How many photos and videos were removed on <paramref name="day"/>, by this device's own calendar.</summary>
    Task<int> RemovedOnAsync(DateOnly day, CancellationToken ct);

    /// <summary>Adds <paramref name="count"/> to those removed on <paramref name="day"/>; a negative count takes away, down to none.</summary>
    Task AddRemovedAsync(DateOnly day, int count, CancellationToken ct);

    /// <summary>
    /// The photos and videos backed up on <paramref name="day"/>, by this device's own calendar, each by the key
    /// <see cref="AddBackedUpAsync"/> was given, so that one sent to a second location that day is not counted again.
    /// </summary>
    Task<IReadOnlySet<string>> BackedUpOnAsync(DateOnly day, CancellationToken ct);

    /// <summary>Adds these photos and videos to those backed up on <paramref name="day"/>; days before it are forgotten.</summary>
    Task AddBackedUpAsync(DateOnly day, IEnumerable<string> items, CancellationToken ct);

    /// <summary>The plan a paired phone last shared with this device, or null when none has.</summary>
    Task<Entitlement?> SharedAsync(CancellationToken ct);

    /// <summary>Keeps the plan a paired phone shared, in place of any before it; null forgets it.</summary>
    Task KeepSharedAsync(Entitlement? plan, CancellationToken ct);

    /// <summary>The plan of the account last signed in to, as its server last said it; null when none was.</summary>
    Task<KeptAccountPlan?> AccountPlanAsync(CancellationToken ct);

    /// <summary>Keeps the account's plan, in place of any before it; null forgets it.</summary>
    Task KeepAccountPlanAsync(KeptAccountPlan? plan, CancellationToken ct);

    /// <summary>The free plan's count of removals on each day of <paramref name="year"/> that has one.</summary>
    Task<IReadOnlyDictionary<DateOnly, int>> RemovedInAsync(int year, CancellationToken ct);

    /// <summary>
    /// Adds to what was cleaned up on <paramref name="day"/>: photos and videos removed, Pro's too, and bytes freed from
    /// the device. A negative count takes away, down to none. Kept since growth step 7, for Year in review.
    /// </summary>
    Task AddCleanedAsync(DateOnly day, int removed, long freed, CancellationToken ct);

    /// <summary>What was cleaned up on each day of <paramref name="year"/> that has a record, first to last.</summary>
    Task<IReadOnlyList<CleanedDay>> CleanedInAsync(int year, CancellationToken ct);

    /// <summary>
    /// The day the person accepted the note asking them to keep a backup, and with it the terms of use, on this device
    /// or one paired with it; null when they have not.
    /// </summary>
    Task<DateOnly?> AcceptedAsync(CancellationToken ct);

    /// <summary>Keeps the day the note was accepted, in place of any before it.</summary>
    Task KeepAcceptedAsync(DateOnly day, CancellationToken ct);

    /// <summary>Whether this device has seen the plan renew since the person was last told of a cancellation, so that the next one is to be told.</summary>
    Task<bool> SeenRenewingAsync(CancellationToken ct);

    /// <summary>Keeps whether the plan was seen to renew; false once the person has been told that it was cancelled.</summary>
    Task KeepSeenRenewingAsync(bool seen, CancellationToken ct);

    /// <summary>The plan chosen for testing in a development build; <see cref="TestPlan.AsBought"/> when none was.</summary>
    Task<TestPlan> TestPlanAsync(CancellationToken ct);

    /// <summary>Keeps the plan chosen for testing, until another is.</summary>
    Task KeepTestPlanAsync(TestPlan plan, CancellationToken ct);
}

/// <summary>What was cleaned up on a day.</summary>
/// <param name="Day">The day, by the device's own calendar.</param>
/// <param name="Removed">Photos and videos removed, on any plan.</param>
/// <param name="Freed">Bytes freed from the device.</param>
public sealed record CleanedDay(DateOnly Day, int Removed, long Freed);
