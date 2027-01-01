using LiteDB;
using Trovolve.Domain.Entities;
using Trovolve.Domain.Repositories;

namespace Trovolve.Infrastructure.Persistence;

/// <summary>Each day's count of removals, what was backed up today, the plan a paired phone shared, the account's plan, the day the terms of use were accepted, whether the plan was seen to renew, and a development build's plan for testing, kept in the database with everything else.</summary>
/// <remarks>Each method answers at once; its token is checked first, as nothing it does takes long enough to stop part way.</remarks>
internal sealed class LiteDbPlanStore : IPlanStore
{
    private readonly ILiteCollection<RemovedDocument> _removed;
    private readonly ILiteCollection<SharedDocument> _shared;
    private readonly ILiteCollection<AccountPlanDocument> _account;
    private readonly ILiteCollection<CleanedDocument> _cleaned;
    private readonly ILiteCollection<AcceptedDocument> _accepted;
    private readonly ILiteCollection<TestPlanDocument> _test;
    private readonly ILiteCollection<BackedUpDocument> _backedUp;
    private readonly ILiteCollection<RenewingDocument> _renewing;

    /// <summary>Uses a database that other stores share; the caller disposes it.</summary>
    /// <param name="db">The shared database.</param>
    public LiteDbPlanStore(LiteDatabase db)
    {
        LiteDbMapping.Prepare<RemovedDocument>();
        LiteDbMapping.Prepare<SharedDocument>();
        _removed = db.GetCollection<RemovedDocument>("removals_by_day");
        _shared = db.GetCollection<SharedDocument>("shared_plan");
        LiteDbMapping.Prepare<AccountPlanDocument>();
        _account = db.GetCollection<AccountPlanDocument>("account_plan");
        LiteDbMapping.Prepare<CleanedDocument>();
        _cleaned = db.GetCollection<CleanedDocument>("cleaned_by_day");
        LiteDbMapping.Prepare<AcceptedDocument>();
        _accepted = db.GetCollection<AcceptedDocument>("terms_accepted");
        LiteDbMapping.Prepare<TestPlanDocument>();
        _test = db.GetCollection<TestPlanDocument>("test_plan");
        LiteDbMapping.Prepare<BackedUpDocument>();
        _backedUp = db.GetCollection<BackedUpDocument>("backups_by_day");
        LiteDbMapping.Prepare<RenewingDocument>();
        _renewing = db.GetCollection<RenewingDocument>("plan_renewing");
    }

    /// <inheritdoc />
    public Task<IReadOnlySet<string>> BackedUpOnAsync(DateOnly day, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlySet<string>>((_backedUp.FindById(Key(day))?.Items ?? []).ToHashSet(StringComparer.Ordinal));
    }

    /// <inheritdoc />
    public Task AddBackedUpAsync(DateOnly day, IEnumerable<string> items, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        // One day's record at a time: two backups ending together would each read the same list.
        lock (_backedUp)
        {
            var key = Key(day);
            var was = _backedUp.FindById(key)?.Items ?? [];
            _backedUp.DeleteMany(d => d.Id != key);
            _backedUp.Upsert(new BackedUpDocument { Id = key, Items = [.. was.Union(items, StringComparer.Ordinal)] });
        }
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<bool> SeenRenewingAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_renewing.FindById("seen") is not null);
    }

    /// <inheritdoc />
    public Task KeepSeenRenewingAsync(bool seen, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (seen) _renewing.Upsert(new RenewingDocument { Id = "seen" });
        else _renewing.Delete("seen");
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<TestPlan> TestPlanAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        // A plan no longer offered for testing (Pro paid once, until 2026-12-22) leaves the plan as bought.
        return Task.FromResult(Enum.TryParse(_test.FindById("test")?.Plan, out TestPlan plan) ? plan : TestPlan.AsBought);
    }

    /// <inheritdoc />
    public Task KeepTestPlanAsync(TestPlan plan, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        _test.Upsert(new TestPlanDocument { Id = "test", Plan = plan.ToString() });
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<DateOnly?> AcceptedAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_accepted.FindById("accepted") is { } d ? Day(d.Day) : (DateOnly?)null);
    }

    /// <inheritdoc />
    public Task KeepAcceptedAsync(DateOnly day, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        _accepted.Upsert(new AcceptedDocument { Id = "accepted", Day = Key(day) });
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<IReadOnlyDictionary<DateOnly, int>> RemovedInAsync(int year, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var prefix = Year(year);
        return Task.FromResult<IReadOnlyDictionary<DateOnly, int>>(_removed.Find(d => d.Id.StartsWith(prefix)).ToDictionary(d => Day(d.Id), d => d.Count));
    }

    /// <inheritdoc />
    public Task AddCleanedAsync(DateOnly day, int removed, long freed, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        // One day's record at a time: two clean-ups ending together would each read the same figures.
        lock (_cleaned)
        {
            var key = Key(day);
            var was = _cleaned.FindById(key);
            _cleaned.Upsert(new CleanedDocument { Id = key, Removed = Math.Max(0, (was?.Removed ?? 0) + removed), Freed = Math.Max(0, (was?.Freed ?? 0) + freed) });
        }
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<CleanedDay>> CleanedInAsync(int year, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var prefix = Year(year);
        return Task.FromResult<IReadOnlyList<CleanedDay>>([.. _cleaned.Find(d => d.Id.StartsWith(prefix)).Select(d => new CleanedDay(Day(d.Id), d.Removed, d.Freed)).OrderBy(d => d.Day)]);
    }

    /// <inheritdoc />
    public Task<int> RemovedOnAsync(DateOnly day, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_removed.FindById(Key(day))?.Count ?? 0);
    }

    /// <inheritdoc />
    public Task AddRemovedAsync(DateOnly day, int count, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        // One count at a time: two removals ending together would each read the same count.
        lock (_removed)
        {
            var key = Key(day);
            _removed.Upsert(new RemovedDocument { Id = key, Count = Math.Max(0, (_removed.FindById(key)?.Count ?? 0) + count) });
        }
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<Entitlement?> SharedAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        // A plan of a kind no longer sold (Pro paid once, until 2026-12-22) counts as none shared.
        return Task.FromResult(_shared.FindById("shared") is { } d && Enum.TryParse(d.Kind, out PlanKind kind)
            ? new Entitlement(d.Tier, kind, Time(d.StartedUtcTicks), Time(d.UntilUtcTicks), d.SharedBy)
            : null);
    }

    /// <inheritdoc />
    public Task KeepSharedAsync(Entitlement? plan, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (plan is null) _shared.Delete("shared");
        else _shared.Upsert(new SharedDocument
        {
            Id = "shared", Tier = plan.Tier, Kind = plan.Kind.ToString(), SharedBy = plan.SharedBy,
            StartedUtcTicks = plan.Started?.UtcTicks, UntilUtcTicks = plan.Until?.UtcTicks,
        });
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<KeptAccountPlan?> AccountPlanAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (_account.FindById("account") is not { } d) return Task.FromResult<KeptAccountPlan?>(null);
        var plan = d.Tier == PlanTier.Free ? null : new BoughtPlan(new Entitlement(d.Tier, d.Kind, Time(d.StartedUtcTicks), Time(d.UntilUtcTicks), Renews: d.Renews), d.BoughtIn);
        return Task.FromResult<KeptAccountPlan?>(new KeptAccountPlan(d.For, d.StoreId, plan));
    }

    /// <inheritdoc />
    public Task KeepAccountPlanAsync(KeptAccountPlan? plan, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (plan is null)
        {
            _account.Delete("account");
            return Task.CompletedTask;
        }
        var has = plan.Plan?.Plan ?? Entitlement.Free;
        _account.Upsert(new AccountPlanDocument
        {
            Id = "account", For = plan.For, StoreId = plan.StoreId, Tier = has.Tier, Kind = has.Kind, BoughtIn = plan.Plan?.BoughtIn,
            StartedUtcTicks = has.Started?.UtcTicks, UntilUtcTicks = has.Until?.UtcTicks, Renews = has.Renews,
        });
        return Task.CompletedTask;
    }

    private static string Key(DateOnly day) => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static DateOnly Day(string key) => DateOnly.ParseExact(key, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static string Year(int year) => year.ToString("0000", System.Globalization.CultureInfo.InvariantCulture) + "-";

    private static DateTimeOffset? Time(long? utcTicks) => utcTicks is { } t ? new DateTimeOffset(t, TimeSpan.Zero) : null;

    private sealed class RemovedDocument
    {
        /// <summary>The day, by this device's own calendar: "2026-11-13".</summary>
        [BsonId] public string Id { get; set; } = string.Empty;
        /// <summary>How many photos and videos were removed that day.</summary>
        public int Count { get; set; }
    }

    private sealed class CleanedDocument
    {
        /// <summary>The day, by this device's own calendar: "2026-11-17".</summary>
        [BsonId] public string Id { get; set; } = string.Empty;
        /// <summary>Photos and videos removed that day, on any plan.</summary>
        public int Removed { get; set; }
        /// <summary>Bytes freed from the device that day.</summary>
        public long Freed { get; set; }
    }

    private sealed class BackedUpDocument
    {
        /// <summary>The day, by this device's own calendar: "2026-12-22".</summary>
        [BsonId] public string Id { get; set; } = string.Empty;
        /// <summary>The photos and videos backed up that day, by their keys.</summary>
        public List<string> Items { get; set; } = [];
    }

    private sealed class RenewingDocument
    {
        /// <summary>The one record, there while a plan seen to renew has not been said to be cancelled: "seen".</summary>
        [BsonId] public string Id { get; set; } = string.Empty;
    }

    private sealed class TestPlanDocument
    {
        public string Id { get; set; } = string.Empty;
        /// <summary>The plan's name, as <see cref="TestPlan"/> writes it.</summary>
        public string Plan { get; set; } = string.Empty;
    }

    private sealed class AcceptedDocument
    {
        /// <summary>The one record of it: "accepted".</summary>
        [BsonId] public string Id { get; set; } = string.Empty;
        /// <summary>The day the terms of use were accepted: "2026-11-23".</summary>
        public string Day { get; set; } = string.Empty;
    }

    private sealed class AccountPlanDocument
    {
        /// <summary>The one record of the account's plan: "account".</summary>
        [BsonId] public string Id { get; set; } = string.Empty;
        /// <summary>A mark of the sign-in it was asked with.</summary>
        public string For { get; set; } = string.Empty;
        /// <summary>What the stores are told the account is called.</summary>
        public string StoreId { get; set; } = string.Empty;
        /// <summary>Which plan; free when the account had none.</summary>
        public PlanTier Tier { get; set; }
        /// <summary>How it is paid for.</summary>
        public PlanKind Kind { get; set; }
        /// <summary>The store it was bought in; null when it was given.</summary>
        public string? BoughtIn { get; set; }
        /// <summary>When it began, in UTC ticks.</summary>
        public long? StartedUtcTicks { get; set; }
        /// <summary>When it renews or ends, in UTC ticks.</summary>
        public long? UntilUtcTicks { get; set; }
        /// <summary>It renews then, rather than ending.</summary>
        public bool Renews { get; set; }
    }

    private sealed class SharedDocument
    {
        /// <summary>The one record of a shared plan: "shared".</summary>
        [BsonId] public string Id { get; set; } = string.Empty;
        /// <summary>Which plan.</summary>
        public PlanTier Tier { get; set; }
        /// <summary>How it is paid for, as <see cref="PlanKind"/> writes it.</summary>
        public string Kind { get; set; } = string.Empty;
        /// <summary>The phone that shared it.</summary>
        public string? SharedBy { get; set; }
        /// <summary>When it began, in UTC ticks.</summary>
        public long? StartedUtcTicks { get; set; }
        /// <summary>When it renews or ends, in UTC ticks; null when it never does.</summary>
        public long? UntilUtcTicks { get; set; }
    }
}
