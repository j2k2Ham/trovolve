using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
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
/// <param name="HasPassword">Whether the account has a password; null when this device is signed in to none.</param>
public sealed record AccountDevices(AccountAnswer Answer, IReadOnlyList<AccountDevice> Devices, string Self, bool? HasPassword);

/// <summary>How far a sign-in in the browser has got.</summary>
public enum BrowserStage
{
    /// <summary>The person is at Google or Apple.</summary>
    Waiting,
    /// <summary>This device is signed in.</summary>
    Done,
    /// <summary>It ended without signing in.</summary>
    Failed,
}

/// <summary>The latest sign-in in the browser.</summary>
/// <param name="Stage">How far it has got.</param>
/// <param name="Address">Where the browser is sent; null once it is over.</param>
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
    private readonly ILogger<AccountSignIn> _log;
    // One thing at a time, so that a device just signed in anew is not taken for signed out by a question asked with its last key.
    private readonly SemaphoreSlim _turn = new(1, 1);
    private readonly Lock _reading = new();
    private readonly Lock _travelling = new();
    // The one sign-in in the browser that may still come back: beginning another, or giving up, ends the one before.
    private Trip? _trip;
    // Read from the system once: a Mac may ask the person each time.
    private bool _read;
    private Kept? _kept;

    /// <summary>The account as <paramref name="server"/> keeps it, with this device's sign-in in <paramref name="secrets"/>.</summary>
    /// <param name="server">The servers that keep accounts.</param>
    /// <param name="secrets">Where this device's sign-in is kept.</param>
    /// <param name="self">This device's own id, and the name its person gave it.</param>
    /// <param name="device">What this device is.</param>
    /// <param name="log">The program's log, which is never given an email address.</param>
    public AccountSignIn(IAccountServer server, IAccountSecrets secrets, IPairingStore self, AccountDeviceKind device, ILogger<AccountSignIn> log)
    {
        _server = server;
        _secrets = secrets;
        _self = self;
        _device = device;
        _log = log;
    }

    /// <summary>Whether this build has accounts, and this device a safe place for a sign-in.</summary>
    public bool Available => _server.Available && _secrets.Available;

    /// <summary>The email this device is signed in with; null when it is not. Answered from this device alone.</summary>
    public string? Email => Current()?.Email;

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

    /// <summary>Begins a sign-in with Google or Apple, which the person finishes in their browser and which comes back to this computer's <paramref name="port"/>.</summary>
    /// <exception cref="AccountException">It could not begin, and why.</exception>
    public async Task<BrowserSignInState> StartBrowserAsync(AccountProvider provider, int port, CancellationToken ct)
    {
        var ticket = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(24));
        var begun = await _server.StartBrowserAsync(provider, port, ticket, ct);
        var state = new BrowserSignInState(BrowserStage.Waiting, begun.Address);
        lock (_travelling) _trip = new Trip(ticket, provider, begun.Secret, state);
        return state;
    }

    /// <summary>Gives up the sign-in in the browser: should the browser come back later, it signs nothing in.</summary>
    public void CancelBrowser()
    {
        lock (_travelling) _trip = null;
    }

    /// <summary>The browser came back: signs this device in, or in again to the same account, and gives the account's email.</summary>
    /// <param name="ticket">The mark of the sign-in it was sent out with, without which it is no browser of ours.</param>
    /// <param name="answer">What it brought back; null when Google or Apple gave none.</param>
    /// <param name="refusal">Neon's word for why there is no answer.</param>
    /// <param name="ct">Stops it only before the answer is used.</param>
    /// <exception cref="AccountException">This device was not signed in, and why.</exception>
    public async Task<string> ReturnedAsync(string? ticket, string? answer, string? refusal, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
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
            return email;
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
            throw new AccountException(refusal == "account_not_linked"
                // Somebody signed up with this address and never confirmed it, perhaps not its owner. A code from its inbox settles whose it is.
                ? $"Your email address has a Trovolve account that is not confirmed yet. Sign in with an emailed code once; after that, {trip.Provider} works too."
                : $"{trip.Provider} did not sign you in. Try again, or sign in another way.");
        }
        var email = string.Empty;
        await InTurnAsync(async () =>
        {
            var person = await _server.FinishBrowserAsync(trip.Secret, answer, ct);
            if (Current() is { } before && !IsSame(before.Email, person.Email))
            {
                // Not kept here, so it is ended there; should that fail it ends by itself within days.
                try { await _server.EndSessionAsync(person.Session, ct); }
                catch (AccountException ex) { TrovolveLog.AccountFailed(_log, ex, "Ending the other account's session"); }
                throw new AccountException($"With {trip.Provider} you signed in as {person.Email}, which is another Trovolve account. Choose the one for {before.Email}, or sign out here first.");
            }
            await FinishAsync(person, $"{trip.Provider} signed you in, but Trovolve could not finish. Try again.", ct);
            email = person.Email;
        }, ct);
        return email;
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
            if (Current() is { } kept && await _server.PassAsync(kept.Session, ct) is { } pass) await _server.RemoveDeviceAsync(pass, id, ct);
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
            var told = true;
            try
            {
                // Signed out on the server and here, or here at least: not stopped between the two.
                await _server.SignOutAsync(kept.Key, CancellationToken.None);
                await _server.EndSessionAsync(kept.Session, CancellationToken.None);
            }
            catch (AccountException ex)
            {
                TrovolveLog.AccountFailed(_log, ex, "Signing out on the server");
                told = false;
            }
            Forget();
            TrovolveLog.AccountSignedOut(_log);
            return told;
        }
        finally { _turn.Release(); }
    }

    /// <summary>Deletes the account, with every device's sign-in. No photo, backup or subscription is touched.</summary>
    /// <exception cref="AccountException">It could not be, and why.</exception>
    public async Task<AccountAnswer> DeleteAsync(CancellationToken ct)
    {
        await _turn.WaitAsync(ct);
        try
        {
            if (Current() is not { } kept) return AccountAnswer.SignedOut;
            // Deleted there and forgotten here: not stopped between the two.
            if (await _server.PassAsync(kept.Session, ct) is not { } pass || !await _server.DeleteAccountAsync(pass, CancellationToken.None)) return AccountAnswer.SignInAgain;
            Forget();
            TrovolveLog.AccountDeleted(_log);
            return AccountAnswer.Done;
        }
        finally { _turn.Release(); }
    }

    /// <summary>Signs in with an address, never over another account.</summary>
    private Task InTurnAsync(string address, Func<Task> signIn, CancellationToken ct) => InTurnAsync(async () =>
    {
        if (Current() is { } before && !IsSame(before.Email, address)) throw new AccountException("Sign out first, then sign in with another email address.");
        await signIn();
    }, ct);

    private static bool IsSame(string email, string other) => string.Equals(email, other, StringComparison.OrdinalIgnoreCase);

    /// <summary>Signs in one at a time.</summary>
    private async Task InTurnAsync(Func<Task> signIn, CancellationToken ct)
    {
        await _turn.WaitAsync(ct);
        try { await signIn(); }
        finally { _turn.Release(); }
        TrovolveLog.AccountSignedIn(_log);
    }

    private async Task FinishAsync(AccountSession person, string unfinished, CancellationToken ct)
    {
        try
        {
            var pass = await _server.PassAsync(person.Session, ct) ?? throw new AccountException("The new session gave no pass.");
            var id = Guid.Parse(await _self.SelfIdAsync(ct)).ToString("D");
            var key = await _server.AddDeviceAsync(pass, id, _device.Kind, await _self.SelfNameAsync(ct) ?? _device.Name, ct);
            Keep(new Kept(person.Email, key, person.Session));
        }
        catch (Exception ex) when (ex is AccountException or IOException or UnauthorizedAccessException)
        {
            TrovolveLog.AccountFailed(_log, ex, "Signing in");
            throw new AccountException(unfinished, ex);
        }
    }

    private async Task<AccountDevices> ListAsync(CancellationToken ct)
    {
        var self = Guid.Parse(await _self.SelfIdAsync(ct)).ToString("D");
        if (Current() is not { } kept) return new(AccountAnswer.SignedOut, [], self, null);
        if (await _server.AccountAsync(kept.Key, ct) is not { } account)
        {
            Forget();
            TrovolveLog.AccountSignedOut(_log);
            return new(AccountAnswer.SignedOut, [], self, null);
        }
        var devices = await _server.PassAsync(kept.Session, ct) is { } pass ? await _server.DevicesAsync(pass, ct) : null;
        return devices is null ? new(AccountAnswer.SignInAgain, [], self, account.HasPassword) : new(AccountAnswer.Done, devices, self, account.HasPassword);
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
            (_kept, _read) = (kept, true);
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
    /// <param name="Back">The browser came back, as it may once.</param>
    private sealed record Trip(string Ticket, AccountProvider Provider, string Secret, BrowserSignInState State, bool Back = false);

    /// <summary>What keeps this device signed in.</summary>
    /// <param name="Email">The account's email.</param>
    /// <param name="Key">The device's own key.</param>
    /// <param name="Session">The person's session, which outlives its use by some days.</param>
    internal sealed record Kept(string Email, string Key, string Session);
}

/// <summary>The kept sign-in's JSON, written by code made when Trovolve is built, so that a phone's trimmed app keeps it.</summary>
[JsonSerializable(typeof(AccountSignIn.Kept))]
internal sealed partial class AccountJson : JsonSerializerContext;
