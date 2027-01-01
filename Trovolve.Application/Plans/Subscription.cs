using Microsoft.Extensions.Logging;
using Trovolve.Application.Accounts;
using Trovolve.Domain.Entities;
using Trovolve.Domain.Repositories;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Application.Plans;

/// <summary>How buying a plan ended.</summary>
public enum PlanPurchase
{
    /// <summary>Bought, and on.</summary>
    Bought,
    /// <summary>The person put the store's sheet away.</summary>
    Cancelled,
    /// <summary>Waiting for a parent to agree, or a payment to clear.</summary>
    Pending,
    /// <summary>Nothing was asked of the store: the person must sign in to a Trovolve account first.</summary>
    SignIn,
    /// <summary>Bought, but the account's server could not be told yet; it is told by itself later.</summary>
    Waiting,
    /// <summary>What this phone's store has belongs to another Trovolve account.</summary>
    OtherAccount,
}

/// <summary>Why what was bought in this phone's store is not the plan here.</summary>
public enum PlanWaits
{
    /// <summary>It is, or nothing was bought.</summary>
    No,
    /// <summary>The person is not signed in.</summary>
    SignIn,
    /// <summary>It belongs to another Trovolve account.</summary>
    OtherAccount,
    /// <summary>The account could not be asked for it yet; it is asked again by itself.</summary>
    Account,
}

/// <summary>The plan now.</summary>
/// <param name="Plan">The plan.</param>
/// <param name="BoughtIn">The store it was bought in; null on the free plan, and when it was given or shared by a phone.</param>
/// <param name="Over">It is the free plan for certain, and not only as the account is signed out or out of reach.</param>
public sealed record PlanNow(Entitlement Plan, string? BoughtIn, bool Over);

/// <summary>A plan as offered: what it is, and its price as the store says.</summary>
/// <param name="Kind">The plan.</param>
/// <param name="Product">The store's product, with its price.</param>
public sealed record PlanOffer(PlanKind Kind, StoreProduct Product);

/// <summary>
/// The plan the person has, and buying one. Where there are accounts the plan is the account's (#190), whichever store and
/// device it was bought on; in a build without them, what this phone's store says was bought. A computer also has the plan
/// a paired phone last told it of, until that plan's end.
/// </summary>
public sealed class Subscription
{
    private readonly IPlanStore _store;
    private readonly TimeProvider _time;
    private readonly IAppStore? _app;
    private readonly DevMode _dev;
    private readonly ILogger<Subscription> _log;
    private readonly AccountPlan? _account;
    // What the store last said was bought, for when it cannot be reached: a store gone quiet does not take Pro away.
    private Entitlement _lastBought = Entitlement.Free;
    // The plan is asked for every minute, and prices change a few times a year.
    private static readonly TimeSpan OffersStand = TimeSpan.FromHours(1);
    private Offered? _offered;

    /// <summary>The plan kept in <paramref name="store"/>, and bought through <paramref name="app"/> where the device has a store.</summary>
    /// <param name="store">What this device keeps of the plan.</param>
    /// <param name="time">The clock a plan's end is compared with.</param>
    /// <param name="app">The phone's own store; null on a computer.</param>
    /// <param name="log">The program's log, told when the store cannot be reached.</param>
    /// <param name="dev">Whether this is a development build, in which a plan can be chosen for testing; off when not given.</param>
    /// <param name="account">The plan of the person's account; null in a program that has none.</param>
    public Subscription(IPlanStore store, TimeProvider time, IAppStore? app, ILogger<Subscription> log, DevMode? dev = null, AccountPlan? account = null)
    {
        // A build that names no servers has no accounts, and its plan is the store's alone.
        _account = account is { Available: true } ? account : null;
        _log = log;
        _store = store;
        _time = time;
        _app = app;
        _dev = dev ?? DevMode.Off;
    }

    /// <summary>The person came back to Trovolve: the account is asked how it stands (<see cref="AccountPlan.CheckAsync"/>), where there are accounts.</summary>
    public Task CheckAccountAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return _account is null ? Task.CompletedTask : _account.CheckAsync(ct);
    }

    /// <summary>
    /// The plan chosen for testing, in a development build; null in any other, where there is none to choose.
    /// </summary>
    public async Task<TestPlan?> TestPlanAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return _dev.On ? await _store.TestPlanAsync(ct) : null;
    }

    /// <summary>Chooses the plan to test as, until another is chosen; <see cref="TestPlan.AsBought"/> goes back to what was bought.</summary>
    /// <exception cref="InvalidOperationException">This is not a development build.</exception>
    public async Task ChooseTestPlanAsync(TestPlan plan, CancellationToken ct)
    {
        if (!_dev.On) throw new InvalidOperationException("Plans for testing are only in a development build.");
        await _store.KeepTestPlanAsync(plan, ct);
    }

    /// <summary>What the store is called, or null on a computer, which has none.</summary>
    public string? StoreName => _app?.Name;

    /// <summary>
    /// The plan now: in a development build, the plan chosen for testing, when one is; otherwise the account's, or in a build
    /// without accounts what was bought through this device's store, when that is Pro; otherwise the plan a paired phone
    /// shared, while it stands; otherwise the free plan. When the store or the account cannot be reached, what it last said
    /// stands.
    /// </summary>
    public async Task<Entitlement> CurrentAsync(CancellationToken ct) => (await NowAsync(ct)).Plan;

    /// <summary>The plan now, with where it was bought, and whether Pro is over for certain.</summary>
    public async Task<PlanNow> NowAsync(CancellationToken ct)
    {
        var now = _time.GetUtcNow();
        if (_dev.On && TestPlanEntitlements.At(await _store.TestPlanAsync(ct), now) is { } test) return new(test, test.Pro ? StoreName : null, !test.Pro);
        var over = true;
        if (_account is not null)
        {
            var (plan, boughtIn, known) = await _account.CurrentAsync(ct);
            if (plan.Pro) return new(plan, boughtIn, Over: false);
            over = known;
        }
        else if (await BoughtAsync(now, ct) is { Pro: true } bought) return new(bought, StoreName, Over: false);
        return await _store.SharedAsync(ct) is { } shared && shared.StandsAt(now) ? new(shared, null, Over: false) : new(Entitlement.Free, null, over);
    }

    /// <summary>
    /// Whether Pro is over for certain: only then is anything undone that Pro was keeping, such as Hidden. A device signed
    /// out, or that cannot ask at the day a plan renews, only waits.
    /// </summary>
    public async Task<bool> EndedAsync(CancellationToken ct) => (await NowAsync(ct)).Over;

    /// <summary>
    /// Whether the person is to be told that <paramref name="plan"/> was cancelled (#200): this device saw it renew, it no
    /// longer does, and <see cref="CancellationToldAsync"/> has not been called since. A plan a paired phone shared is
    /// that phone's to tell of, and one cancelled before this device first saw it is no news.
    /// </summary>
    /// <param name="plan">The plan, as <see cref="NowAsync"/> has just said.</param>
    /// <param name="ct">Stops asking.</param>
    public async Task<bool> CancelledAsync(Entitlement plan, CancellationToken ct)
    {
        // One given with the account has no kind: nobody pays for it, so nobody cancels it.
        if (plan.SharedBy is not null || plan.Kind == PlanKind.None) return false;
        var seen = await _store.SeenRenewingAsync(ct);
        if (!plan.Renews) return seen;
        if (!seen) await _store.KeepSeenRenewingAsync(true, ct);
        return false;
    }

    /// <summary>The person has been told that the plan was cancelled: not again, unless it renews and is cancelled once more.</summary>
    public async Task CancellationToldAsync(CancellationToken ct)
    {
        // Renewed again since it was said: the next cancellation is still to be told.
        if (!(await CurrentAsync(ct)).Renews) await _store.KeepSeenRenewingAsync(false, ct);
    }

    /// <summary>Why what was bought in this phone's store is not the plan here, on the free plan.</summary>
    /// <param name="now">The plan, as <see cref="NowAsync"/> has just said.</param>
    /// <param name="ct">Stops asking.</param>
    public async Task<PlanWaits> WaitsAsync(PlanNow now, CancellationToken ct)
    {
        if (_account is null || now.Plan.Pro) return PlanWaits.No;
        var signedIn = _account.SignedIn;
        if (signedIn && _account.Elsewhere) return PlanWaits.OtherAccount;
        if (now.Over || !(await BoughtAsync(_time.GetUtcNow(), ct)).Pro) return PlanWaits.No;
        return signedIn ? PlanWaits.Account : PlanWaits.SignIn;
    }

    private async Task<Entitlement> BoughtAsync(DateTimeOffset now, CancellationToken ct)
    {
        if (_app is null) return Entitlement.Free;
        try
        {
            return _lastBought = PlanProducts.PlanFrom(await _app.PurchasesAsync(ct), now);
        }
        catch (StoreException ex)
        {
            TrovolveLog.StoreUnreachable(_log, ex);
            return _lastBought.StandsAt(now) ? _lastBought : Entitlement.Free;
        }
    }

    /// <summary>The plans for sale, with the store's prices of the last hour; none on a computer, or while the store cannot be reached.</summary>
    public async Task<IReadOnlyList<PlanOffer>> OffersAsync(CancellationToken ct)
    {
        if (_app is null) return [];
        if (_offered is { } said && _time.GetUtcNow() - said.At < OffersStand) return said.Offers;
        IReadOnlyList<StoreProduct> products;
        try { products = await _app.ProductsAsync(PlanProducts.All, ct); }
        // No price is shown that the store has not given: without one, nothing is offered.
        catch (StoreException ex)
        {
            TrovolveLog.StoreUnreachable(_log, ex);
            return [];
        }
        PlanOffer[] offers = [.. products.Select(p => new PlanOffer(PlanProducts.KindOf(p.Id), p)).Where(o => o.Kind != PlanKind.None)];
        // A store that names none yet is asked again.
        if (offers.Length > 0) _offered = new(offers, _time.GetUtcNow());
        return offers;
    }

    /// <summary>
    /// Buys a plan through the store, for the account where there are accounts, answering how it ended; a computer cannot
    /// buy one.
    /// </summary>
    /// <exception cref="InvalidOperationException">There is no store here, or the plan is not sold.</exception>
    /// <exception cref="StoreException">The store could not sell it, or the account has a plan this store cannot change.</exception>
    /// <exception cref="AccountException">The account could not be reached; nothing was asked of the store.</exception>
    public async Task<PlanPurchase> BuyAsync(PlanKind kind, CancellationToken ct)
    {
        var app = _app ?? throw new InvalidOperationException("Plans are bought in Trovolve on a phone or tablet.");
        var id = PlanProducts.IdOf(kind) ?? throw new InvalidOperationException("That plan is not for sale.");
        if (_account is null) return Ended(await app.BuyAsync(id, null, ct));
        if (await _account.StoreIdAsync(ct) is not { } storeId) return PlanPurchase.SignIn;
        // Two stores know nothing of each other, and both would charge.
        if (await _account.CurrentAsync(ct) is { Plan.Pro: true } has && has.BoughtIn != app.Name)
            throw new StoreException(has.BoughtIn is null ? "Your account has Trovolve Pro already." : $"Your account has a Trovolve plan already, bought in {Named(has.BoughtIn)}. Change it there.");
        var ended = Ended(await app.BuyAsync(id, storeId, ct));
        if (ended != PlanPurchase.Bought) return ended;
        // Paid for: the account is told whoever has stopped waiting.
        await _account.RefreshAnewAsync(CancellationToken.None);
        if ((await _account.CurrentAsync(CancellationToken.None)).Plan.Pro) return PlanPurchase.Bought;
        return _account.Elsewhere ? PlanPurchase.OtherAccount : PlanPurchase.Waiting;
    }

    /// <summary>Asks the store again for what was bought with the same account, and answers with the plan then.</summary>
    /// <exception cref="InvalidOperationException">There is no store here.</exception>
    public async Task<Entitlement> RestoreAsync(CancellationToken ct)
    {
        var app = _app ?? throw new InvalidOperationException("Purchases are restored in Trovolve on a phone or tablet.");
        await app.RestoreAsync(ct);
        if (_account is not null) await _account.RefreshAnewAsync(ct);
        return await CurrentAsync(ct);
    }

    private static PlanPurchase Ended(StoreAnswer answer) => answer switch
    {
        StoreAnswer.Bought => PlanPurchase.Bought,
        StoreAnswer.Pending => PlanPurchase.Pending,
        _ => PlanPurchase.Cancelled,
    };

    // "the App Store", but "Google Play".
    private static string Named(string store) => store == "App Store" ? "the App Store" : store;

    /// <summary>Opens the store's page for changing or cancelling the subscription.</summary>
    /// <exception cref="InvalidOperationException">There is no store here.</exception>
    public Task ManageAsync(CancellationToken ct)
        => (_app ?? throw new InvalidOperationException("Subscriptions are managed in Trovolve on a phone or tablet.")).ManageAsync(ct);

    /// <summary>
    /// Keeps the plan a paired phone says it has. A Pro plan is kept, named by the phone, until its end; a phone that says
    /// it is on the free plan takes back only a plan it shared itself, so that another phone's plan still stands.
    /// </summary>
    /// <param name="phone">What the phone is called.</param>
    /// <param name="plan">The plan it says it has.</param>
    /// <param name="ct">Stops it before anything is kept.</param>
    public async Task ShareFromAsync(string phone, Entitlement plan, CancellationToken ct)
    {
        if (plan.Pro) await _store.KeepSharedAsync(plan with { SharedBy = phone }, ct);
        else if (await _store.SharedAsync(ct) is { } shared && shared.SharedBy == phone) await _store.KeepSharedAsync(null, ct);
    }

    /// <summary>
    /// Takes back the plan a phone shared once this computer has forgotten it: the computer goes back to the free plan
    /// until another paired phone on Pro next tells it of its plan.
    /// </summary>
    /// <param name="phone">What the phone is called, as it named itself when sharing.</param>
    /// <param name="ct">Stops it before anything changes.</param>
    public async Task ForgetPhoneAsync(string phone, CancellationToken ct)
    {
        if (await _store.SharedAsync(ct) is { } shared && shared.SharedBy == phone) await _store.KeepSharedAsync(null, ct);
    }

    /// <summary>What the store last offered.</summary>
    /// <param name="Offers">The plans, with its prices.</param>
    /// <param name="At">When it said so.</param>
    private sealed record Offered(IReadOnlyList<PlanOffer> Offers, DateTimeOffset At);
}
