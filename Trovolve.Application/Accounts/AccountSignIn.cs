using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Web;
using Microsoft.Extensions.Logging;
using Trovolve.Application.Plans;
using Trovolve.Domain.Repositories;
using Trovolve.Domain.Services;

namespace Trovolve.Application.Accounts;

/// <summary>What came of asking something of the account that needs the person proven.</summary>
public enum AccountAnswer
{
    /// <summary>It was done.</summary>
    Done,
    /// <summary>The person must sign in again first: they last did too long ago.</summary>
    SignInAgain,
    /// <summary>This device is no longer signed in: it was removed from another, or the account was deleted.</summary>
    SignedOut,
}

/// <summary>The devices an account is signed in on, when they could be listed.</summary>
/// <param name="Answer">Whether they could.</param>
/// <param name="Devices">The devices, latest first; empty when they could not.</param>
/// <param name="Self">This device's own id among them.</param>
/// <param name="Account">What the account is signed in to with; null when this device is signed in to none.</param>
public sealed record AccountDevices(AccountAnswer Answer, IReadOnlyList<AccountDevice> Devices, string Self, AccountRead? Account);

/// <summary>What came of deleting the account.</summary>
/// <param name="Answer">Whether it was.</param>
/// <param name="AppleLeft">Apple still lists Trovolve among the person's apps, until they remove it there.</param>
public sealed record AccountDeleted(AccountAnswer Answer, bool AppleLeft = false);

/// <summary>How far a sign-in in the browser has got.</summary>
public enum BrowserStage
{
    /// <summary>The person is at Google or Apple.</summary>
    Waiting,
    /// <summary>This device is signed in.</summary>
    Done,
    /// <summary>It ended without signing in.</summary>
    Failed,
    /// <summary>The person closed the phone's sign-in page.</summary>
    Closed,
    /// <summary>It was not begun: the person must sign in here again before another sign-in is connected.</summary>
    SignInAgain,
}

/// <summary>What the browser did as it came back.</summary>
/// <param name="Email">The address Google or Apple signed the person in with.</param>
/// <param name="Provider">Which of the two.</param>
/// <param name="Connected">It was connected to the account this device is signed in to, rather than signing the device in.</param>
public sealed record BrowserReturned(string Email, AccountProvider Provider, bool Connected);

/// <summary>The latest sign-in in the browser.</summary>
/// <param name="Stage">How far it has got.</param>
/// <param name="Address">Where the browser is sent; null once it is over, and where the device opens the page itself.</param>
/// <param name="Problem">Why it failed, for the person to read; null when it has not.</param>
public sealed record BrowserSignInState(BrowserStage Stage, string? Address = null, string? Problem = null);

/// <summary>What a device calls itself as it signs in.</summary>
/// <param name="Kind">"phone", "tablet" or "computer".</param>
/// <param name="Name">Its name, unless the person gave it one of their own.</param>
public sealed record AccountDeviceKind(string Kind, string Name);

/// <summary>
/// The person's Trovolve account on this device (Jamie, 2026-12-24): signing in with an emailed code, a password, or
/// Google or Apple in the browser, the devices signed in, signing out and deleting the account. What keeps the device signed in stays here, sealed by the system
/// (<see cref="IAccountSecrets"/>), and is never given to the page.
/// </summary>
public sealed class AccountSignIn
{
    /// <summary>The fewest characters a new password may have (Jamie, 2026-12-24), and the most Neon Auth takes.</summary>
    private const int ShortestPassword = 10, LongestPassword = 128;

    private readonly IAccountServer _server;
    private readonly IAccountSecrets _secrets;
    private readonly IPairingStore _self;
    private readonly AccountDeviceKind _device;
    private readonly TermsAcceptance _terms;
    private readonly ILogger<AccountSignIn> _log;
    private readonly IWebSignIn? _sheet;
    // One thing at a time, so that a device just signed in anew is not taken for signed out by a question asked with its last key.
    private readonly SemaphoreSlim _turn = new(1, 1);
    private readonly Lock _reading = new();
    private readonly Lock _travelling = new();
    // The one sign-in in the browser that may still come back: beginning another, or giving up, ends the one before.
    private Trip? _trip;
    // Somebody who proved who they are, while the account has no room for this device; only until Trovolve stops.
    private Crowded? _crowded;
    // Read from the system once: a Mac may ask the person each time.
    private bool _read;
    private Kept? _kept;

    /// <summary>The account as <paramref name="server"/> keeps it, with this device's sign-in in <paramref name="secrets"/>.</summary>
    /// <param name="server">The servers that keep accounts.</param>
    /// <param name="secrets">Where this device's sign-in is kept.</param>
    /// <param name="self">This device's own id, and the name its person gave it.</param>
    /// <param name="device">What this device is.</param>
    /// <param name="terms">The day the person accepted the terms of use, which the account keeps too.</param>
    /// <param name="log">The program's log, which is never given an email address.</param>
    /// <param name="sheet">The phone's own page for signing in on a website; null on a computer, where the person's browser is sent and comes back by itself.</param>
    public AccountSignIn(IAccountServer server, IAccountSecrets secrets, IPairingStore self, AccountDeviceKind device, TermsAcceptance terms, ILogger<AccountSignIn> log, IWebSignIn? sheet = null)
    {
        _server = server;
        _secrets = secrets;
        _self = self;
        _device = device;
        _terms = terms;
        _log = log;
        _sheet = sheet;
    }

    /// <summary>What a cloud service or our server hands a phone's browser back to: the app's own scheme.</summary>
    private const string AppScheme = "com.lostcreekforge.trovolve.auth";

    /// <summary>Whether this build has accounts, and this device a safe place for a sign-in.</summary>
    public bool Available => _server.Available && _secrets.Available;

    /// <summary>The email this device is signed in with; null when it is not. Answered from this device alone.</summary>
    public string? Email => Current()?.Email;

    /// <summary>
    /// A mark of this sign-in, to know what was learned with it from what was learned with another; null when signed out. It
    /// is made from the device's key, which cannot be worked out from it.
    /// </summary>
    internal string? Mark => Current()?.Mark;

    /// <summary>That mark and the email together, so that they are of one sign-in; null when signed out.</summary>
    internal (string Mark, string Email)? Signed => Current() is { } kept ? (kept.Mark, kept.Email) : null;

    /// <summary>The paired phone that signed this computer in, by its id; null when the person did, or it is signed out.</summary>
    public string? SignedInBy => Current()?.By;

    /// <summary>The person signed this device in. Whoever listens must not wait there for anything of the account.</summary>
    public event Action? SignedIn;

    /// <summary>A pass with which a computer paired with this phone signs in to the account; null when this phone is signed in to none.</summary>
    /// <exception cref="AccountException">The server could not be reached.</exception>
    public async Task<string?> ComputerPassAsync(CancellationToken ct)
    {
        await _turn.WaitAsync(ct);
        try { return Current() is { } kept ? await _server.ComputerPassAsync(kept.Key, ct) : null; }
        finally { _turn.Release(); }
    }

    /// <summary>
    /// Signs this computer in with a paired phone's pass, and out of the account it was in, if any. Should it fail, this
    /// computer stays as it was.
    /// </summary>
    /// <param name="pass">The pass, which works once.</param>
    /// <param name="phone">The phone's id, as it is paired.</param>
    /// <param name="account">The account the phone is on, when known: the paired phones known to share it still do.</param>
    /// <param name="from">The mark of the sign-in this is to take the place of; null for none. With another by now, the person has signed in or out here meanwhile, and that stands.</param>
    /// <param name="ct">Stops it before the pass is used.</param>
    /// <returns>The email signed in with; null when the pass opened nothing, or the person was quicker.</returns>
    /// <exception cref="AccountException">The server could not be reached, or this computer would not keep the sign-in.</exception>
    public async Task<string?> SignInByPhoneAsync(string pass, string phone, string? account, string? from, CancellationToken ct)
    {
        await _turn.WaitAsync(ct);
        try
        {
            var before = Current();
            if (before?.Mark != from) return null;
            var id = await SelfAsync(ct);
            var (name, accepted) = (await NameAsync(ct), await _terms.AcceptedAsync(ct));
            // The pass works once, so what follows is finished whoever has stopped waiting.
            if (await _server.AddComputerAsync(pass, id, name, accepted, CancellationToken.None) is not { } added) return null;
            Keep(new Kept(added.Email, added.Key, null, id, phone));
            await _self.SignedInAsync(account, CancellationToken.None);
            TrovolveLog.AccountSignedIn(_log);
            if (before is not null) await LeaveAsync(before);
            return added.Email;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { throw new AccountException("This computer would not keep the sign-in.", ex); }
        finally { _turn.Release(); }
    }

    /// <summary>Signs this computer out if <paramref name="phone"/> signed it in; whether it was signed out. The server is told when it can be.</summary>
    /// <exception cref="AccountException">This computer would not forget its sign-in.</exception>
    public async Task<bool> SignOutFromAsync(string phone, CancellationToken ct)
    {
        await _turn.WaitAsync(ct);
        try
        {
            if (Current() is not { } kept || kept.By != phone) return false;
            await LeaveAsync(kept);
            Forget();
            TrovolveLog.AccountSignedOut(_log);
            return true;
        }
        finally { _turn.Release(); }
    }

    /// <summary>Ends a sign-in on the server; false when it could not be told.</summary>
    private async Task<bool> LeaveAsync(Kept kept)
    {
        try
        {
            await Task.WhenAll(_server.SignOutAsync(kept.Key, CancellationToken.None), kept.Session is { } session ? _server.EndSessionAsync(session, CancellationToken.None) : Task.CompletedTask);
            return true;
        }
        catch (AccountException ex)
        {
            TrovolveLog.AccountFailed(_log, ex, "Signing out on the server");
            return false;
        }
    }

    /// <summary>What this device is called in the account.</summary>
    private async Task<string> NameAsync(CancellationToken ct) => await _self.SelfNameAsync(ct) ?? _device.Name;

    /// <summary>A pass for the person signed in here; null when they must sign in first, as on a computer that a phone signed in.</summary>
    private Task<string?> PassAsync(Kept kept, CancellationToken ct) => kept.Session is { } session ? _server.PassAsync(session, ct) : Task.FromResult<string?>(null);

    /// <summary>
    /// This device was signed out elsewhere, as learned while asking for the plan or the devices, and the person has not been
    /// told of it yet: it was removed on another device, the password was changed, or the account was deleted.
    /// </summary>
    public bool EndedElsewhere { get; private set; }

    /// <summary>The person has been told that this device was signed out elsewhere.</summary>
    public void EndingTold() => EndedElsewhere = false;

    /// <summary>The account as its server has it; null when this device is signed in to none, or learns now that it no longer is.</summary>
    /// <exception cref="AccountException">The server could not be reached.</exception>
    internal async Task<AccountRead?> ReadAsync(CancellationToken ct)
    {
        await _turn.WaitAsync(ct);
        try { return Current() is { } kept ? await OpenedAsync(kept, ct) : null; }
        finally { _turn.Release(); }
    }

    /// <summary>Gives the account a purchase; false when it is another account's.</summary>
    /// <exception cref="AccountException">It could not be given.</exception>
    internal async Task<bool> LinkAsync(PurchaseProof purchase, CancellationToken ct)
    {
        await _turn.WaitAsync(ct);
        try
        {
            if (Current() is not { } kept) throw new AccountException("Signed out before the purchase was given to the account.");
            var linked = await _server.LinkAsync(kept.Key, purchase, ct);
            TrovolveLog.PurchaseLinked(_log, purchase.Store, linked ? "belongs to the account" : "belongs to another account");
            return linked;
        }
        finally { _turn.Release(); }
    }

    /// <summary>
    /// The phones and tablets the account is signed in on already, when somebody signed in here but there is no room for this
    /// device; null when nobody waits.
    /// </summary>
    public IReadOnlyList<AccountDevice>? Full => _crowded?.Devices;

    /// <summary>Signs one of those out, and this device in.</summary>
    /// <exception cref="AccountException">It could not be, and why.</exception>
    public Task MakeRoomAsync(string id, CancellationToken ct) => InTurnAsync(async () =>
    {
        const string unfinished = "Trovolve could not finish signing in. Sign in again.";
        if (_crowded is not { } crowded) throw new AccountException(Over);
        if (await _server.PassAsync(crowded.Person.Session, ct) is not { } pass || !await _server.RemoveDeviceAsync(pass, id, ct))
        {
            _crowded = null;
            throw new AccountException(unfinished);
        }
        // The other is signed out by now: this one is signed in whoever has stopped waiting.
        await FinishAsync(crowded.Person, unfinished, CancellationToken.None);
    }, ct);

    /// <summary>Leaves the account as it is, and this device signed out.</summary>
    public Task LeaveFullAsync(CancellationToken ct) => InTurnAsync(async () =>
    {
        if (_crowded is not { } crowded) return;
        _crowded = null;
        await EndAsync(crowded.Person.Session, ct);
    }, ct);

    /// <summary>Has a sign-in code emailed.</summary>
    /// <exception cref="AccountException">It could not be, and why.</exception>
    public Task SendCodeAsync(string email, CancellationToken ct) => _server.SendCodeAsync(Address(email), ct);

    /// <summary>Signs this device in with an emailed code, or in again to the same account.</summary>
    /// <exception cref="AccountException">It could not be, and why.</exception>
    public async Task SignInAsync(string email, string code, CancellationToken ct)
    {
        var address = Address(email);
        var digits = Digits(code);
        await InTurnAsync(address, async () =>
        {
            var person = await _server.SignInAsync(address, digits, ct);
            // The code works once and is used now, so what follows is finished whoever has stopped waiting.
            await FinishAsync(person, "The code was right, but Trovolve could not finish signing in. Ask for another code and try again.", CancellationToken.None);
        }, ct);
    }

    /// <summary>Signs this device in with the account's password, or in again to the same account.</summary>
    /// <exception cref="AccountException">It could not be, and why.</exception>
    public async Task SignInWithPasswordAsync(string email, string password, CancellationToken ct)
    {
        var address = Address(email);
        if (password.Length == 0) throw new AccountException("Type your password.");
        await InTurnAsync(address, async () =>
            await FinishAsync(await _server.SignInWithPasswordAsync(address, password, ct), "The password was right, but Trovolve could not finish signing in. Try again.", ct), ct);
    }

    /// <summary>Has a code emailed that sets the account's password: its first, a new one, or a new account's.</summary>
    /// <exception cref="AccountException">It could not be, and why.</exception>
    public Task SendPasswordCodeAsync(string email, CancellationToken ct) => _server.SendPasswordCodeAsync(Address(email), ct);

    /// <summary>Sets the account's password with the emailed code, which signs every device out, and signs this one in again with it.</summary>
    /// <exception cref="AccountException">It could not be, and why.</exception>
    public async Task SetPasswordAsync(string email, string code, string password, CancellationToken ct)
    {
        var address = Address(email);
        // The code works once, so what is typed is looked at before it is used.
        var digits = Digits(code);
        if (!IsStrong(password)) throw new AccountException($"Use a password of at least {ShortestPassword} characters, with a capital letter, a number and a special character such as ! or ?.");
        if (password.Length > LongestPassword) throw new AccountException($"Use a password of at most {LongestPassword} characters.");
        await InTurnAsync(address, async () =>
        {
            ct.ThrowIfCancellationRequested();
            // Set there, which ends this device's key, and signed in anew here: not stopped between the two.
            await _server.SetPasswordAsync(address, digits, password, CancellationToken.None);
            Forget();
            const string unfinished = "Your password was set, but Trovolve could not finish signing in. Sign in with your new password.";
            AccountSession person;
            try { person = await _server.SignInWithPasswordAsync(address, password, CancellationToken.None); }
            catch (AccountException ex) { throw new AccountException(unfinished, ex); }
            await FinishAsync(person, unfinished, CancellationToken.None);
        }, ct);
    }

    /// <summary>The latest sign-in in the browser.</summary>
    public BrowserSignInState Browser
    {
        get { lock (_travelling) return _trip?.State ?? new(BrowserStage.Failed, Problem: Over); }
    }

    private const string Over = "That sign-in is over. Try again.";

    /// <summary>
    /// Begins a sign-in with Google or Apple, which the person finishes in their browser and which comes back to this
    /// computer's <paramref name="port"/>, or on the phone's own page for it, which comes back to the app.
    /// </summary>
    /// <exception cref="AccountException">It could not begin, and why.</exception>
    public Task<BrowserSignInState> StartBrowserAsync(AccountProvider provider, int port, CancellationToken ct) => BeginAsync(provider, port, null, ct);

    private async Task<BrowserSignInState> BeginAsync(AccountProvider provider, int port, string? connects, CancellationToken ct)
    {
        var ticket = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(24));
        var begun = await _server.StartBrowserAsync(provider, _sheet is null ? port : null, ticket, ct);
        var trip = new Trip(ticket, provider, begun.Secret, new(BrowserStage.Waiting, _sheet is null ? begun.Address : null), new CancellationTokenSource(), Connects: connects);
        Replace(trip);
        if (_sheet is not null) Travelling = TravelAsync(_sheet, trip, new Uri(begun.Address));
        return trip.State;
    }

    /// <summary>The sign-in on the phone's own page, done once it is over; how it ended is <see cref="Browser"/>'s to say.</summary>
    public Task Travelling { get; private set; } = Task.CompletedTask;

    private async Task TravelAsync(IWebSignIn sheet, Trip trip, Uri address)
    {
        try
        {
            var back = await sheet.SignInAsync(address, AppScheme, trip.Closing.Token);
            // The answer works once and is used now, whoever has stopped waiting.
            await ReturnedAsync(back.Query, CancellationToken.None);
        }
        catch (OperationCanceledException) { End(trip, new(BrowserStage.Closed)); }
        // Already said, unless it came back with another sign-in's ticket.
        catch (AccountException ex) { End(trip, new(BrowserStage.Failed, Problem: ex.Message)); }
        catch (IOException ex)
        {
            TrovolveLog.AccountFailed(_log, ex, $"Opening the page to sign in with {trip.Provider}");
            End(trip, new(BrowserStage.Failed, Problem: $"The page to sign in with {trip.Provider} could not be opened. Try again, or sign in another way."));
        }
    }

    // The one before, if any, ends here, and its page is put away.
    private void Replace(Trip? trip)
    {
        Trip? before;
        lock (_travelling) (before, _trip) = (_trip, trip);
        before?.Closing.Cancel();
    }

    /// <summary>
    /// Begins a sign-in with Google or Apple that is connected to the account this device is signed in to, so that both open
    /// it. As it lets somebody in for good, the person must have signed in here within the last minutes.
    /// </summary>
    /// <exception cref="AccountException">It could not begin, and why.</exception>
    public async Task<BrowserSignInState> StartConnectingAsync(AccountProvider provider, int port, CancellationToken ct)
    {
        await _turn.WaitAsync(ct);
        try
        {
            if (Current() is not { } kept) throw new AccountException($"Sign in here first, then connect {provider}.");
            if (await PassAsync(kept, ct) is not { } pass || !await _server.IsFreshAsync(pass, ct)) return new(BrowserStage.SignInAgain);
            return await BeginAsync(provider, port, kept.Email, ct);
        }
        finally { _turn.Release(); }
    }

    /// <summary>Gives up the sign-in in the browser: should the browser come back later, it signs nothing in.</summary>
    public void CancelBrowser() => Replace(null);

    /// <summary>The browser came back: signs this device in, or in again to the same account, or connects the sign-in it brought to it.</summary>
    /// <param name="query">
    /// What its address brought: the mark of the sign-in it was sent out with, without which it is no browser of ours, and
    /// either an answer or Neon's word for why Google or Apple gave none.
    /// </param>
    /// <param name="ct">Stops it only before the answer is used.</param>
    /// <exception cref="AccountException">This device was not signed in, and why.</exception>
    public async Task<BrowserReturned> ReturnedAsync(string query, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var brought = HttpUtility.ParseQueryString(query);
        var (ticket, answer, refusal) = (brought["ticket"], brought["neon_auth_session_verifier"], brought["error"]);
        Trip trip;
        lock (_travelling)
        {
            if (_trip is not { Back: false } waiting || waiting.Ticket != ticket) throw new AccountException(Over);
            _trip = trip = waiting with { Back = true };
        }
        try
        {
            // The answer works once, so what follows is finished whoever has stopped waiting.
            var email = await FinishBrowserAsync(trip, answer, refusal, CancellationToken.None);
            End(trip, new(BrowserStage.Done));
            return new(email, trip.Provider, trip.Connects is not null);
        }
        catch (AccountException ex)
        {
            End(trip, new(BrowserStage.Failed, Problem: ex.Message));
            throw;
        }
    }

    private async Task<string> FinishBrowserAsync(Trip trip, string? answer, string? refusal, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(answer))
        {
            // Neon's word came by way of the browser, so only what looks like one is written down.
            var word = refusal is { Length: > 0 and <= 60 } && refusal.All(c => char.IsAsciiLetterLower(c) || c == '_') ? refusal : "nothing it knows";
            TrovolveLog.AccountFailed(_log, new AccountException($"The browser brought back {word}."), $"Signing in with {trip.Provider}");
            // Somebody signed up with this address and never confirmed it, perhaps not its owner. A code from its inbox settles whose it is.
            throw new AccountException((refusal == "account_not_linked", trip.Connects is not null) switch
            {
                (true, false) => $"Your email address has a Trovolve account that is not confirmed yet. Sign in with an emailed code once; after that, {trip.Provider} works too.",
                (true, true) => $"The email address of that {trip.Provider} Account has a Trovolve account that is not confirmed yet. Sign out, sign in once with a code emailed to that address, then sign in here again and connect it.",
                (false, false) => $"{trip.Provider} did not sign you in. Try again, or sign in another way.",
                (false, true) => $"{trip.Provider} did not sign you in, so nothing was connected. Try again.",
            });
        }
        var email = string.Empty;
        await InTurnAsync(async () =>
        {
            var person = await _server.FinishBrowserAsync(trip.Secret, answer, ct);
            if (trip.Connects is not null) await ConnectAsync(trip, person, ct);
            else if (!await IsThisAccountAsync(person.Email, ct))
            {
                await EndAsync(person.Session, ct);
                throw new AccountException($"With {trip.Provider} you signed in as {person.Email}, which is another Trovolve account. Choose the one for {Current()!.Email}, or sign out here first.");
            }
            else await FinishAsync(person, $"{trip.Provider} signed you in, but Trovolve could not finish. Try again.", ct);
            email = person.Email;
        }, ct);
        return email;
    }

    /// <summary>Connects the person the browser signed in to the account of this device, which stays signed in as it was.</summary>
    private async Task ConnectAsync(Trip trip, AccountSession person, CancellationToken ct)
    {
        try
        {
            // Signed out here meanwhile, or in to another: not the account the person was connecting to.
            if (Current() is not { } kept || kept.Email != trip.Connects) throw new AccountException(Over);
            if (await _server.PassAsync(person.Session, ct) is not { } theirs || await PassAsync(kept, ct) is not { } mine || !await _server.ConnectAsync(mine, theirs, ct))
                throw new AccountException($"It is too long since you signed in here, so nothing was connected. Press Connect {trip.Provider} again.");
            TrovolveLog.AccountConnected(_log, trip.Provider);
        }
        finally { await EndAsync(person.Session, ct); }
    }

    /// <summary>Ends a session not kept here; should that fail it ends by itself within days.</summary>
    private async Task EndAsync(string session, CancellationToken ct)
    {
        try { await _server.EndSessionAsync(session, ct); }
        catch (AccountException ex) { TrovolveLog.AccountFailed(_log, ex, "Ending a session not kept"); }
    }

    /// <summary>Whether signing in with this address stays in the account this device is signed in to, if it is to any.</summary>
    private async Task<bool> IsThisAccountAsync(string email, CancellationToken ct)
    {
        if (Current() is not { } before || IsSame(before.Email, email)) return true;
        // Its key ended there, this device is signed in to none.
        return await _server.AccountAsync(before.Key, ct) is not { } account || account.SignIns.Any(s => IsSame(s.Email, email));
    }

    // Unless the person gave it up or began another meanwhile.
    private void End(Trip trip, BrowserSignInState state)
    {
        lock (_travelling) if (_trip == trip) _trip = trip with { State = state };
    }

    /// <summary>The devices the account is signed in on. Learning that this one no longer is, this device forgets its sign-in.</summary>
    /// <exception cref="AccountException">They could not be asked for, and why.</exception>
    public async Task<AccountDevices> DevicesAsync(CancellationToken ct)
    {
        await _turn.WaitAsync(ct);
        try { return await ListAsync(ct); }
        finally { _turn.Release(); }
    }

    /// <summary>Signs another device out of the account, and lists those left.</summary>
    /// <exception cref="AccountException">It could not be, and why.</exception>
    public async Task<AccountDevices> RemoveAsync(string id, CancellationToken ct)
    {
        await _turn.WaitAsync(ct);
        try
        {
            // The listing says so itself when the person must sign in again, or this device is signed out.
            if (Current() is { } kept && await PassAsync(kept, ct) is { } pass) await _server.RemoveDeviceAsync(pass, id, ct);
            return await ListAsync(ct);
        }
        finally { _turn.Release(); }
    }

    /// <summary>
    /// Signs this device out. False when the server could not be told: the device is signed out all the same, and stays on
    /// the account's list until it is removed there.
    /// </summary>
    /// <exception cref="AccountException">This device would not forget its sign-in.</exception>
    public async Task<bool> SignOutAsync(CancellationToken ct)
    {
        await _turn.WaitAsync(ct);
        try
        {
            if (Current() is not { } kept) return true;
            // Signed out on the server and here, or here at least: not stopped between the two.
            var told = await LeaveAsync(kept);
            Forget();
            TrovolveLog.AccountSignedOut(_log);
            return told;
        }
        finally { _turn.Release(); }
    }

    /// <summary>Deletes the account, with every device's sign-in, and tells Apple when that was how the person signed in. No photo, backup or subscription is touched.</summary>
    /// <exception cref="AccountException">It could not be, and why.</exception>
    public async Task<AccountDeleted> DeleteAsync(CancellationToken ct)
    {
        await _turn.WaitAsync(ct);
        try
        {
            if (Current() is not { } kept) return new(AccountAnswer.SignedOut);
            // Asked for before the account goes, as the session Apple's token is given for goes with it.
            var (passing, apple) = (PassAsync(kept, ct), AppleTokenAsync(kept.Session, ct));
            await Task.WhenAll(passing, apple);
            // Deleted there and forgotten here: not stopped between the two.
            var deleted = await passing is { } pass ? await _server.DeleteAccountAsync(pass, await apple, CancellationToken.None) : AccountDeletion.SignInAgain;
            if (deleted == AccountDeletion.SignInAgain) return new(AccountAnswer.SignInAgain);
            Forget();
            TrovolveLog.AccountDeleted(_log);
            return new(AccountAnswer.Done, deleted == AccountDeletion.AppleLeft);
        }
        finally { _turn.Release(); }
    }

    /// <summary>Apple's token for this person, or null: an account is deleted whether or not Apple can be told.</summary>
    private async Task<string?> AppleTokenAsync(string? session, CancellationToken ct)
    {
        // Without a session the account cannot be deleted either: the person signs in first.
        if (session is null) return null;
        try { return await _server.AppleTokenAsync(session, ct); }
        catch (AccountException ex)
        {
            TrovolveLog.AccountFailed(_log, ex, "Asking for Apple's token");
            return null;
        }
    }

    /// <summary>Signs in with an address, never over another account.</summary>
    private Task InTurnAsync(string address, Func<Task> signIn, CancellationToken ct) => InTurnAsync(async () =>
    {
        if (!await IsThisAccountAsync(address, ct)) throw new AccountException("Sign out first, then sign in with another email address.");
        await signIn();
    }, ct);

    private static bool IsSame(string email, string other) => string.Equals(email, other, StringComparison.OrdinalIgnoreCase);

    /// <summary>Signs in one at a time.</summary>
    private async Task InTurnAsync(Func<Task> signIn, CancellationToken ct)
    {
        await _turn.WaitAsync(ct);
        try { await signIn(); }
        finally { _turn.Release(); }
    }

    private async Task FinishAsync(AccountSession person, string unfinished, CancellationToken ct)
    {
        try
        {
            var pass = await _server.PassAsync(person.Session, ct) ?? throw new AccountException("The new session gave no pass.");
            var id = await SelfAsync(ct);
            var added = await _server.AddDeviceAsync(pass, id, _device.Kind, await NameAsync(ct), await _terms.AcceptedAsync(ct), ct);
            if (added.Key is not { } key)
            {
                // Not among the account's devices, so whatever sign-in this one had is over too.
                if (Current() is not null) Forget();
                _crowded = new(person, added.Full);
                TrovolveLog.AccountFull(_log, added.Full.Count);
                return;
            }
            Keep(new Kept(person.Email, key, person.Session, id));
            _crowded = null;
            await _self.SignedInAsync(null, CancellationToken.None);
            TrovolveLog.AccountSignedIn(_log);
            SignedIn?.Invoke();
        }
        catch (Exception ex) when (ex is AccountException or IOException or UnauthorizedAccessException)
        {
            TrovolveLog.AccountFailed(_log, ex, "Signing in");
            throw new AccountException(unfinished, ex);
        }
    }

    /// <summary>This device's id in the account: the one it signed in with, as an iPhone's Keychain outlives the app and Trovolve's own data does not.</summary>
    private async Task<string> SelfAsync(CancellationToken ct) => Current()?.Device ?? Guid.Parse(await _self.SelfIdAsync(ct)).ToString("D");

    private async Task<AccountDevices> ListAsync(CancellationToken ct)
    {
        var self = await SelfAsync(ct);
        if (Current() is not { } kept) return new(AccountAnswer.SignedOut, [], self, null);
        // Two servers, and neither needs what the other says.
        var (opening, passing) = (OpenedAsync(kept, ct), PassAsync(kept, ct));
        await Task.WhenAll(opening, passing);
        if (await opening is not { } account) return new(AccountAnswer.SignedOut, [], self, null);
        var devices = await passing is { } pass ? await _server.DevicesAsync(pass, ct) : null;
        return devices is null ? new(AccountAnswer.SignInAgain, [], self, account) : new(AccountAnswer.Done, devices, self, account);
    }

    /// <summary>The account this device's key opens; when it opens none any more, the device forgets its sign-in.</summary>
    private async Task<AccountRead?> OpenedAsync(Kept kept, CancellationToken ct)
    {
        if (await _server.AccountAsync(kept.Key, ct) is { } account) return account;
        Forget();
        EndedElsewhere = true;
        TrovolveLog.AccountSignedOut(_log);
        return null;
    }

    /// <summary>Long enough, with a capital letter, a number, and a special character: neither a letter, a number nor a space.</summary>
    private static bool IsStrong(string password) => password.Length >= ShortestPassword && password.Any(char.IsUpper) && password.Any(char.IsDigit)
        && password.Any(c => !char.IsLetterOrDigit(c) && !char.IsWhiteSpace(c));

    private static string Digits(string code)
    {
        var digits = string.Concat(code.Where(char.IsAsciiDigit));
        return digits.Length == 6 ? digits : throw new AccountException("Type the 6 digits of the code in the email.");
    }

    /// <summary>The address without the spaces around it; refused when it cannot be one.</summary>
    private static string Address(string email)
    {
        var address = email.Trim();
        var at = address.IndexOf('@');
        if (at < 1 || at != address.LastIndexOf('@') || address.IndexOf('.', at) < 0 || address.EndsWith('.') || address.Any(char.IsWhiteSpace))
            throw new AccountException("Type a whole email address, such as name@example.com.");
        return address;
    }

    private Kept? Current()
    {
        lock (_reading)
        {
            if (_read) return _kept;
            _kept = _secrets.Read() is { } text ? Opened(text) : null;
            _read = true;
            return _kept;
        }
    }

    private static Kept? Opened(string text)
    {
        try { return JsonSerializer.Deserialize(text, AccountJson.Default.Kept); }
        // Not something Trovolve wrote: the same as nothing kept, and the person signs in again.
        catch (JsonException) { return null; }
    }

    private void Keep(Kept kept)
    {
        lock (_reading)
        {
            _secrets.Save(JsonSerializer.Serialize(kept, AccountJson.Default.Kept));
            (_kept, _read, EndedElsewhere) = (kept, true, false);
        }
    }

    private void Forget()
    {
        lock (_reading)
        {
            try { _secrets.Forget(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                TrovolveLog.AccountFailed(_log, ex, "Forgetting the sign-in");
                throw new AccountException("This device would not forget your sign-in. Try again.", ex);
            }
            _kept = null;
        }
    }

    /// <summary>A sign-in in the browser.</summary>
    /// <param name="Ticket">Its own mark, which the browser brings back.</param>
    /// <param name="Provider">Where the person signs in.</param>
    /// <param name="Secret">What its answer opens nothing without.</param>
    /// <param name="State">How far it has got.</param>
    /// <param name="Closing">Puts the phone's own page away.</param>
    /// <param name="Back">The browser came back, as it may once.</param>
    /// <param name="Connects">The address this device was signed in with, when the sign-in is to be connected to its account; null when it signs the device in.</param>
    private sealed record Trip(string Ticket, AccountProvider Provider, string Secret, BrowserSignInState State, CancellationTokenSource Closing, bool Back = false, string? Connects = null);

    /// <summary>What keeps this device signed in.</summary>
    /// <param name="Email">The account's email.</param>
    /// <param name="Key">The device's own key.</param>
    /// <param name="Session">The person's session, which outlives its use by some days; null on a computer that a phone signed in.</param>
    /// <param name="Device">The id it signed in with; null in one kept before it was written down.</param>
    /// <param name="By">The paired phone that signed this computer in; null when the person did.</param>
    internal sealed record Kept(string Email, string Key, string? Session, string? Device = null, string? By = null)
    {
        /// <summary>A mark of this sign-in, worked out once, as the plan is asked for at every turn.</summary>
        [JsonIgnore] public string Mark { get; } = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Key)));
    }

    /// <summary>Somebody signed in, on a device their account has no room for.</summary>
    /// <param name="Person">Who.</param>
    /// <param name="Devices">The phones and tablets it is signed in on.</param>
    private sealed record Crowded(AccountSession Person, IReadOnlyList<AccountDevice> Devices);
}

/// <summary>The kept sign-in's JSON, written by code made when Trovolve is built, so that a phone's trimmed app keeps it.</summary>
[JsonSerializable(typeof(AccountSignIn.Kept))]
internal sealed partial class AccountJson : JsonSerializerContext;
