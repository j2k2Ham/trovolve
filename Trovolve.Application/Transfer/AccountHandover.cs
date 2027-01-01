using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Trovolve.Application.Accounts;
using Trovolve.Application.Plans;
using Trovolve.Domain.Repositories;
using Trovolve.Domain.Services;

namespace Trovolve.Application.Transfer;

/// <summary>What the person chose on a computer whose account is not that of the phone being paired.</summary>
public enum PairingAccount
{
    /// <summary>Nothing is paired, and nothing changes.</summary>
    No,
    /// <summary>The computer leaves its account for the phone's, and the two are paired.</summary>
    Switch,
    /// <summary>The two are paired, and the computer stays on its own account.</summary>
    Keep,
}

/// <summary>What is asked when a phone being paired is on another account than the computer.</summary>
/// <param name="Computer">The email the computer is signed in with.</param>
/// <param name="Phone">The email the phone is signed in with.</param>
/// <param name="LosesPro">Switching would end Pro on the computer: its account has a plan, and the phone's has none.</param>
public sealed record AccountQuestion(string Computer, string Phone, bool LosesPro);

/// <summary>How the accounts of a phone and a computer stand once they pair, to be kept with the pairing.</summary>
/// <param name="Account">The account both are on; null when they are not on one.</param>
/// <param name="MaySignIn">The phone may still sign the computer in, at a later backup.</param>
/// <param name="SignedInAs">The email the phone signed the computer in with just now; null when it did not.</param>
public sealed record AccountsSettled(string? Account, bool MaySignIn, string? SignedInAs);

/// <summary>
/// A phone signing the computer it is paired with in to its own account (#236), so that the person types nothing there and
/// the computer asks the server for its plan itself. The phone says which account it is on, and never hands over its own
/// sign-in: where the computer is to sign in, it asks for a pass, which the phone has the server make and which works once.
/// Both halves are here, the phone's and the computer's.
/// </summary>
public sealed class AccountHandover
{
    private readonly Subscription _plan;
    private readonly IPairingStore _pairs;
    private readonly AccountSignIn? _account;
    private readonly TimeProvider _clock;
    private readonly ILogger<AccountHandover> _log;

    /// <summary>The handing over of this device's account, or to this device.</summary>
    /// <param name="plan">Which account this device is on, and whether it has a plan.</param>
    /// <param name="pairs">What each pairing says of the account.</param>
    /// <param name="account">This device's sign-in; null in a build without accounts, which never signs a computer in.</param>
    /// <param name="clock">Times the telling that this device is still there while the server is asked.</param>
    /// <param name="log">The program's log. No address and no pass is written there.</param>
    public AccountHandover(Subscription plan, IPairingStore pairs, AccountSignIn? account, TimeProvider clock, ILogger<AccountHandover> log)
    {
        _plan = plan;
        _pairs = pairs;
        _account = account;
        _clock = clock;
        _log = log;
    }

    /// <summary>Has <paramref name="tell"/> called each time the person signs this device in. It must not wait for anything of the account.</summary>
    public void WhenSignedIn(Action tell)
    {
        if (_account is not null) _account.SignedIn += tell;
    }

    /// <summary>The email this device is signed in with; null when it is signed in to no account.</summary>
    public string? Email => _account?.Signed?.Email;

    /// <summary>On the phone: which account it is on, as it tells its computer.</summary>
    public async Task<JsonObject> MineAsync(CancellationToken ct)
    {
        var (signedIn, here) = await HereAsync(ct);
        return here is null
            ? new JsonObject { ["signedIn"] = signedIn }
            : new JsonObject { ["signedIn"] = signedIn, ["id"] = here.Id, ["email"] = here.Email, ["pro"] = here.Pro };
    }

    /// <summary>On the phone: tells the computer which account it is on, then gives it a pass if it asks for one, until it says one of <paramref name="then"/>.</summary>
    /// <param name="channel">The computer.</param>
    /// <param name="asking">Called when the computer asks the person which account to use, which may take them a while.</param>
    /// <param name="ct">Stops it.</param>
    /// <param name="then">What the computer says once the accounts are settled.</param>
    /// <returns>What it said.</returns>
    public async Task<JsonObject> TellAsync(SecureChannel channel, Action? asking, CancellationToken ct, params string[] then)
    {
        var mine = await channel.MeanwhileAsync(MineAsync, _clock, ct);
        mine["t"] = "account";
        await channel.SendAsync(mine, ct);
        return await AnswerAsync(channel, asking, ct, then);
    }

    /// <summary>On the phone, once the computer knows its account: gives it a pass if it asks for one, until it says one of <paramref name="then"/>.</summary>
    /// <param name="channel">The computer.</param>
    /// <param name="asking">Called when the computer asks the person which account to use.</param>
    /// <param name="ct">Stops it.</param>
    /// <param name="then">What the computer says once the accounts are settled.</param>
    /// <returns>What it said.</returns>
    public async Task<JsonObject> AnswerAsync(SecureChannel channel, Action? asking, CancellationToken ct, params string[] then)
    {
        while (true)
        {
            var said = await channel.ReceiveAsync(ct, ["pass", "asking", "kept", .. then]);
            switch (Wire.Text(said, "t"))
            {
                case "pass":
                    await channel.SendAsync(new JsonObject { ["t"] = "pass", ["pass"] = await channel.MeanwhileAsync(PassAsync, _clock, ct) }, ct);
                    break;
                case "kept":
                    await channel.SendAsync(new JsonObject { ["t"] = "kept" }, ct);
                    break;
                case "asking":
                    asking?.Invoke();
                    break;
                default:
                    return said;
            }
        }
    }

    /// <summary>
    /// On the computer, before a pairing is kept: signs it in to the phone's account when it is signed in to none, and asks
    /// the person when it is on another. Nothing of this computer's has changed when it throws.
    /// </summary>
    /// <param name="channel">The phone, which says first which account it is on.</param>
    /// <param name="phone">The phone.</param>
    /// <param name="ask">Asks the person which account this computer is to use; its token ends when the phone has gone.</param>
    /// <param name="ct">Stops it.</param>
    /// <exception cref="TransferException">The two are not to be paired, and why. The phone has been told.</exception>
    public async Task<AccountsSettled> SettleAsync(SecureChannel channel, Device phone, Func<AccountQuestion, CancellationToken, Task<PairingAccount>> ask, CancellationToken ct)
    {
        var (theyAre, theirs) = Read(await channel.ReceiveAsync(ct, "account"));
        if (_account is null) return new(null, false, null);
        var mark = _account.Mark;
        var (signedIn, mine) = await channel.MeanwhileAsync(HereAsync, _clock, ct);
        if (!theyAre) return new(null, !signedIn, null);
        if (!signedIn)
        {
            // Out of reach of the server, they pair all the same, and the next backup signs this computer in.
            return await TakeAsync(channel, phone, theirs?.Id, null, ct) is { } email ? new(theirs?.Id, false, email) : new(null, _account.Mark is null, null);
        }
        if (mine is null || theirs is null)
            throw await RefuseAsync(channel, "Trovolve could not tell whether both are on the same account, so nothing was paired. Check the internet connection on both, then try again.", null, ct);
        if (mine.Id == theirs.Id) return new(mine.Id, false, null);

        await channel.SendAsync(new JsonObject { ["t"] = "asking" }, ct);
        // Put away should the phone go, which shows when it is next told that this computer is still there.
        using var asking = CancellationTokenSource.CreateLinkedTokenSource(ct);
        PairingAccount chosen;
        try { chosen = await channel.MeanwhileAsync(_ => ask(new AccountQuestion(mine.Email, theirs.Email, mine.Pro && !theirs.Pro), asking.Token), _clock, ct); }
        finally { await asking.CancelAsync(); }
        switch (chosen)
        {
            case PairingAccount.Keep:
                // Heard from once more, so that a phone that stopped while the person was choosing is not paired here alone.
                await channel.SendAsync(new JsonObject { ["t"] = "kept" }, ct);
                await channel.ReceiveAsync(ct, "kept");
                return new(null, false, null);
            case PairingAccount.Switch:
                return await TakeAsync(channel, phone, theirs.Id, mark, ct) is { } email
                    ? new(theirs.Id, false, email)
                    : throw await RefuseAsync(channel, "The computer could not be signed in to the phone's account, so nothing was paired or changed. Check the internet connection on both, then try again.", null, ct);
            default:
                throw await RefuseAsync(channel, "Nothing was paired, as No was chosen on the computer.", "Nothing was paired. This computer keeps the account it is signed in to.", ct);
        }
    }

    /// <summary>
    /// On the computer, when a phone paired earlier says which account it is on: signs this computer in to it, if it is signed
    /// in to none and has not been since they were paired. It never leaves an account for another.
    /// </summary>
    /// <param name="channel">The phone.</param>
    /// <param name="phone">The phone.</param>
    /// <param name="said">What it said of its account.</param>
    /// <param name="ct">Stops it.</param>
    public async Task MeetAsync(SecureChannel channel, Device phone, JsonObject? said, CancellationToken ct)
    {
        var (theyAre, theirs) = Read(said);
        if (_account is null || !theyAre || await _pairs.GetAsync(phone.Id, ct) is not { } pair) return;
        var (signedIn, mine) = await channel.MeanwhileAsync(HereAsync, _clock, ct);
        string? both;
        if (signedIn) both = mine is not null && mine.Id == theirs?.Id ? mine.Id : null;
        else if (pair.MaySignIn && (pair.Account is null || pair.Account == theirs?.Id) && await TakeAsync(channel, phone, theirs?.Id, null, ct) is not null) both = theirs?.Id;
        else return;
        // Unknown for want of a connection is not known to differ.
        if (both != pair.Account && (both is not null || (mine is not null && theirs is not null))) await _pairs.KeepAccountAsync(phone.Id, both, false, ct);
    }

    /// <summary>On the computer: this phone signed it in, so forgetting the phone signs it out.</summary>
    public bool SignedInBy(string phoneId) => _account?.SignedInBy == phoneId;

    /// <summary>On the computer: forgets the pairing with a phone, and signs this computer out if that phone signed it in.</summary>
    /// <exception cref="TransferException">This computer would not forget its sign-in: nothing was forgotten.</exception>
    public async Task ForgetAsync(string phoneId, CancellationToken ct)
    {
        try
        {
            var signedOut = _account is not null && await _account.SignOutFromAsync(phoneId, ct);
            // Once signed out, the rest is done whoever stops waiting.
            await _pairs.ForgetAsync(phoneId, CancellationToken.None);
            if (signedOut) await _pairs.LetSharersSignInAsync(CancellationToken.None);
        }
        catch (AccountException ex) { throw new TransferException(ex.Message); }
    }

    // Whether this device is signed in, and to which account, when that is known.
    private async Task<(bool SignedIn, AccountHere? Here)> HereAsync(CancellationToken ct)
    {
        try
        {
            var here = await _plan.AccountAsync(ct);
            return (here is not null, here);
        }
        catch (AccountException ex)
        {
            TrovolveLog.AccountFailed(_log, ex, "Asking which account this device is on");
            return (true, null);
        }
    }

    // A pass for the computer; null when the server gives none, which the computer then does without.
    private async Task<string?> PassAsync(CancellationToken ct)
    {
        try { return _account is null ? null : await _account.ComputerPassAsync(ct); }
        catch (AccountException ex)
        {
            TrovolveLog.AccountFailed(_log, ex, "Asking for a pass for the computer");
            return null;
        }
    }

    // Signs this computer in with a pass the phone gives, in place of the sign-in of this mark, or of none; the email signed
    // in with, or null when it could not be.
    private async Task<string?> TakeAsync(SecureChannel channel, Device phone, string? account, string? from, CancellationToken ct)
    {
        await channel.SendAsync(new JsonObject { ["t"] = "pass" }, ct);
        var given = await channel.ReceiveAsync(ct, "pass");
        if (TextOf(given, "pass") is not { } pass) return null;
        try { return await channel.MeanwhileAsync(stop => _account!.SignInByPhoneAsync(pass, phone.Id, account, from, stop), _clock, ct); }
        catch (AccountException ex)
        {
            TrovolveLog.AccountFailed(_log, ex, "Signing in by a phone");
            return null;
        }
    }

    // Tells the phone why nothing was paired; what to throw here, in words of its own when this computer's differ.
    private static async Task<TransferException> RefuseAsync(SecureChannel channel, string why, string? here, CancellationToken ct)
    {
        await channel.SendAsync(new JsonObject { ["t"] = "stop", ["why"] = why }, ct);
        return new TransferException(here ?? why);
    }

    private static (bool SignedIn, AccountHere? Account) Read(JsonObject? said)
        => said is null ? (false, null) : (Wire.Is(said, "signedIn"), TextOf(said, "id") is { } id && TextOf(said, "email") is { } email ? new AccountHere(id, email, Wire.Is(said, "pro")) : null);

    private static string? TextOf(JsonObject said, string name) => said[name] is JsonValue value && value.TryGetValue(out string? text) ? text : null;
}
