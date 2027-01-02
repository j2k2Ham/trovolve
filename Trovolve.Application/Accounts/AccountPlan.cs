using Microsoft.Extensions.Logging;
using Trovolve.Domain.Entities;
using Trovolve.Domain.Repositories;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Application.Accounts;

/// <summary>The plan of the account this device is signed in to, as far as this device knows it.</summary>
/// <param name="Plan">The plan; the free plan when it has none, or none is known.</param>
/// <param name="BoughtIn">The store it was bought in; null when there is none, or it was given.</param>
/// <param name="Known">
/// Whether that is so for certain. It is not while the device is signed out, or while a plan that renews has passed its end
/// and the account cannot be asked: what is undone when Pro ends must then wait.
/// </param>
public sealed record AccountPlanNow(Entitlement Plan, string? BoughtIn, bool Known);

/// <summary>The account this device is signed in to, as a phone and a computer being paired tell each other of it.</summary>
/// <param name="Id">What tells it from any other, whichever of its addresses each is signed in with: the id stores know it by.</param>
/// <param name="Email">The email this device is signed in with.</param>
/// <param name="Pro">It has a plan.</param>
public sealed record AccountHere(string Id, string Email, bool Pro);

/// <summary>
/// The plan of the person's Trovolve account on this device (#190): asked of the account's server about once an hour, or
/// once a minute while the account has none, and kept here until its end for when that cannot be reached. A purchase that
/// stands in this phone's store is given to the account when the account does not have it yet.
/// </summary>
/// <param name="account">The account.</param>
/// <param name="store">Where the plan is kept.</param>
/// <param name="time">The clock its end is compared with.</param>
/// <param name="log">The program's log.</param>
/// <param name="app">The phone's own store; null on a computer.</param>
public sealed class AccountPlan(AccountSignIn account, IPlanStore store, TimeProvider time, ILogger<AccountPlan> log, IAppStore? app)
{
    private static readonly TimeSpan Every = TimeSpan.FromHours(1), Again = TimeSpan.FromMinutes(1), JustNow = TimeSpan.FromSeconds(10);
    private static readonly AccountPlanNow Unknown = new(Entitlement.Free, null, Known: false);

    private readonly Lock _gate = new();
    private Task _asking = Task.CompletedTask;
    // The last time the server was asked, for which sign-in, and whether it answered.
    private (string For, DateTimeOffset At, bool Answered)? _asked;

    /// <summary>Whether this build has accounts, so that a plan belongs to one.</summary>
    public bool Available => account.Available;

    /// <summary>Whether this device is signed in.</summary>
    public bool SignedIn => account.Mark is not null;

    /// <summary>A plan bought in this phone's store belongs to another Trovolve account, as the server last said.</summary>
    public bool Elsewhere { get; private set; }

    /// <summary>
    /// The plan now. The server is waited for only when nothing is known of this sign-in, or the plan kept has passed its
    /// end, and then at most once a minute; otherwise it is asked beside whatever this answers.
    /// </summary>
    public async Task<AccountPlanNow> CurrentAsync(CancellationToken ct)
    {
        if (account.Mark is not { } mark) return Unknown;
        var kept = await KeptAsync(mark, ct);
        if (!Stands(kept))
        {
            if (IsDue(mark, Again))
            {
                await RefreshAsync(ct);
                kept = await KeptAsync(mark, ct);
            }
        }
        // Nobody waits for it: it says itself what went wrong. An account with no plan may be given one any minute, on another device.
        else if (IsDue(mark, kept!.Plan is null ? Again : Every)) _ = RefreshAsync(CancellationToken.None);
        if (kept is null) return Unknown;
        if (kept.Plan is not { } plan) return Unknown with { Known = true };
        return Stands(kept) ? new(plan.Plan, plan.BoughtIn, Known: true) : Unknown with { Known = !plan.Plan.Renews };
    }

    /// <summary>The account signed in to here, as its server last said; null when this device is signed in to none.</summary>
    /// <exception cref="AccountException">Nothing is known of it yet, and the server could not be reached.</exception>
    public async Task<AccountHere?> WhoAsync(CancellationToken ct)
    {
        // Asks the server when nothing is known of this sign-in.
        var now = await CurrentAsync(ct);
        if (account.Signed is not { } signed) return null;
        return await KeptAsync(signed.Mark, ct) is { } kept ? new(kept.StoreId, signed.Email, now.Plan.Pro) : throw new AccountException(OutOfReach);
    }

    private const string OutOfReach = "Trovolve could not reach your account. Check the internet connection, then try again.";

    /// <summary>
    /// What a store is told the account is called, asked of the server now, so that nothing is sold to an account already on
    /// Pro; null when this device is signed in to none.
    /// </summary>
    /// <exception cref="AccountException">The server could not be reached.</exception>
    public async Task<string?> StoreIdAsync(CancellationToken ct)
    {
        await RefreshAnewAsync(ct);
        if (account.Mark is not { } mark) return null;
        bool answered;
        lock (_gate) answered = _asked is { Answered: true } asked && asked.For == mark;
        return answered ? (await KeptAsync(mark, ct))!.StoreId : throw new AccountException(OutOfReach);
    }

    /// <summary>
    /// The person came back to Trovolve: asks the server how the account stands, as this device may have been signed out or a
    /// plan bought meanwhile. Not when it answered a moment ago, or could not be reached within the minute.
    /// </summary>
    public Task CheckAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return account.Mark is { } mark && IsDue(mark, JustNow) ? RefreshAsync(ct) : Task.CompletedTask;
    }

    /// <summary>Asks the server for the plan, with whoever is asking already.</summary>
    public Task RefreshAsync(CancellationToken ct)
    {
        lock (_gate)
        {
            // Shared by everyone who asks, so none of them stops it; each request has a time limit of its own.
            if (_asking.IsCompleted) _asking = Task.Run(AskAsync, CancellationToken.None);
            return _asking.WaitAsync(ct);
        }
    }

    /// <summary>Asks the server after this moment, as once something was bought.</summary>
    public async Task RefreshAnewAsync(CancellationToken ct)
    {
        Task before;
        lock (_gate) before = _asking;
        await before.WaitAsync(ct);
        await RefreshAsync(ct);
    }

    private async Task AskAsync()
    {
        // Signed out, the account is read as none, and nothing is kept.
        var mark = account.Mark ?? string.Empty;
        var ct = CancellationToken.None;
        var answered = false;
        try
        {
            // The store is asked meanwhile, as what stands there is needed whatever the account says.
            var (reading, standing) = (account.ReadAsync(ct), StandingAsync(ct));
            await Task.WhenAll(reading, standing);
            if (await reading is not { } read) return;
            // Kept before the purchases are looked at, so that one that cannot be linked takes nothing away.
            if (read.Plan is not null) await KeepAsync(mark, read, ct);
            try
            {
                if (await LinkAsync(read.Plan, await standing, ct)) read = await account.ReadAsync(ct) ?? read;
            }
            catch (AccountException) when (read.Plan is null)
            {
                // Paid for and not with the account yet: that it has no plan is no longer to be gone by.
                await store.KeepAccountPlanAsync(null, ct);
                throw;
            }
            await KeepAsync(mark, read, ct);
            answered = true;
        }
        catch (AccountException ex) { TrovolveLog.AccountFailed(log, ex, "Asking for the account's plan"); }
        finally { lock (_gate) _asked = (mark, time.GetUtcNow(), answered); }
    }

    /// <summary>The purchases standing in this phone's store; null on a computer, or when the store cannot say.</summary>
    private async Task<IReadOnlyList<StorePurchase>?> StandingAsync(CancellationToken ct)
    {
        if (app is null) return null;
        try { return await app.PurchasesAsync(ct); }
        catch (StoreException ex)
        {
            TrovolveLog.StoreUnreachable(log, ex);
            return null;
        }
    }

    /// <summary>Gives the account the purchases standing in this phone's store that it does not have; whether it took any.</summary>
    private async Task<bool> LinkAsync(BoughtPlan? has, IReadOnlyList<StorePurchase>? standing, CancellationToken ct)
    {
        if (standing is null) return false;
        var (linked, elsewhere) = (false, false);
        foreach (var purchase in standing)
        {
            if (purchase.Proof is not { } proof || PlanProducts.KindOf(purchase.ProductId) == PlanKind.None || Covers(has, purchase)) continue;
            if (await account.LinkAsync(proof, ct)) linked = true;
            else elsewhere = true;
        }
        Elsewhere = elsewhere;
        return linked;
    }

    // The account has this purchase as it now stands. A store's times are not told to the second alike by phone and server.
    private static bool Covers(BoughtPlan? has, StorePurchase purchase)
        => has is { Plan: var plan } && (plan.Kind, plan.Renews) == (PlanProducts.KindOf(purchase.ProductId), purchase.Renews) && plan.Until.GetValueOrDefault().AddMinutes(1) >= purchase.Expires.GetValueOrDefault();

    private bool Stands(KeptAccountPlan? kept) => kept is not null && (kept.Plan is null || kept.Plan.Plan.StandsAt(time.GetUtcNow()));

    private bool IsDue(string mark, TimeSpan answeredFor)
    {
        lock (_gate) return _asked is not { } asked || asked.For != mark || time.GetUtcNow() - asked.At >= (asked.Answered ? answeredFor : Again);
    }

    // What was kept for another sign-in, or before signing out, says nothing of this one.
    private async Task<KeptAccountPlan?> KeptAsync(string mark, CancellationToken ct) => await store.AccountPlanAsync(ct) is { } kept && kept.For == mark ? kept : null;

    private Task KeepAsync(string mark, AccountRead read, CancellationToken ct) => store.KeepAccountPlanAsync(new(mark, read.StoreId, read.Plan), ct);
}
