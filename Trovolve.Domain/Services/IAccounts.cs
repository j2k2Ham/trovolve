using Trovolve.Domain.Entities;

namespace Trovolve.Domain.Services;

/// <summary>What was asked of a person's account could not be done; the message says why and what to do, for the person to read.</summary>
public sealed class AccountException : Exception
{
    /// <summary>Says why in <paramref name="message"/>.</summary>
    public AccountException(string message) : base(message) { }

    /// <summary>Says why in <paramref name="message"/>, with the error behind it for the log.</summary>
    public AccountException(string message, Exception inner) : base(message, inner) { }
}

/// <summary>A device signed in to an account.</summary>
/// <param name="Id">The device's own lasting id.</param>
/// <param name="Kind">"phone", "tablet" or "computer".</param>
/// <param name="Name">What its person calls it.</param>
/// <param name="SeenAt">When it last asked for the account.</param>
public sealed record AccountDevice(string Id, string Kind, string Name, DateTimeOffset SeenAt);

/// <summary>One of the sign-ins that open an account: an address, and the ways in it has besides an emailed code.</summary>
/// <param name="Email">Its address.</param>
/// <param name="Password">Whether it has a password.</param>
/// <param name="Google">Whether a Google Account opens it.</param>
/// <param name="Apple">Whether an Apple Account opens it.</param>
public sealed record AccountWay(string Email, bool Password, bool Google, bool Apple);

/// <summary>What a device's key may read of its account.</summary>
/// <param name="HasPassword">Whether it is signed in to with a password, and so is sent no sign-in codes.</param>
/// <param name="SignIns">Every sign-in that opens it, the first joined first.</param>
/// <param name="StoreId">What the stores are told it is called as a plan is bought: an id that says nothing of the person.</param>
/// <param name="Plan">Its plan; null when it has none that stands.</param>
public sealed record AccountRead(bool HasPassword, IReadOnlyList<AccountWay> SignIns, string StoreId, BoughtPlan? Plan);

/// <summary>Whose accounts a person can sign in with, in place of a code or a password.</summary>
public enum AccountProvider
{
    /// <summary>A Google Account.</summary>
    Google,
    /// <summary>An Apple Account.</summary>
    Apple,
}

/// <summary>A sign-in the person finishes in their browser.</summary>
/// <param name="Address">Where the browser goes.</param>
/// <param name="Secret">What the answer it brings back opens nothing without; it stays on this device.</param>
public sealed record BrowserSignIn(string Address, string Secret);

/// <summary>A person just signed in.</summary>
/// <param name="Email">The account's email, as the server writes it.</param>
/// <param name="Session">What proves who they are for the next days: a secret.</param>
public sealed record AccountSession(string Email, string Session);

/// <summary>What came of signing a device in: its key, or the phones and tablets the account is signed in on already when it may have no more.</summary>
/// <param name="Key">The device's own key; null when there was no room for it.</param>
/// <param name="Full">The phones and tablets signed in, one of which must go first; empty when there was room.</param>
public sealed record DeviceAdded(string? Key, IReadOnlyList<AccountDevice> Full);

/// <summary>A computer signed in by a phone.</summary>
/// <param name="Email">The email the phone is signed in with.</param>
/// <param name="Key">The computer's own key.</param>
public sealed record ComputerAdded(string Email, string Key);

/// <summary>What came of asking for an account to be deleted.</summary>
public enum AccountDeletion
{
    /// <summary>It was not: the person must sign in again first.</summary>
    SignInAgain,
    /// <summary>It is deleted, and nothing of it is left anywhere.</summary>
    Deleted,
    /// <summary>It is deleted, but Apple still lists Trovolve among the apps the person signs in to, until they remove it there.</summary>
    AppleLeft,
}

/// <summary>
/// The servers that keep accounts, asked by the device's own service and never by the page. A session proves who the
/// person is; from it comes a pass, good for some minutes, that signs devices in and out; a device's key lasts until it
/// is signed out, and does no more than read the account, give it a purchase and, on a phone or tablet, have a computer signed in.
/// </summary>
/// <remarks>Each method throws <see cref="AccountException"/> when the server cannot be reached or refuses.</remarks>
public interface IAccountServer
{
    /// <summary>Whether this build has servers to ask.</summary>
    bool Available { get; }

    /// <summary>Has a sign-in code emailed. Whether the address has an account is never said.</summary>
    Task SendCodeAsync(string email, CancellationToken ct);

    /// <summary>Signs in with an emailed code, making the account at its first.</summary>
    Task<AccountSession> SignInAsync(string email, string code, CancellationToken ct);

    /// <summary>Signs in with the account's password.</summary>
    Task<AccountSession> SignInWithPasswordAsync(string email, string password, CancellationToken ct);

    /// <summary>
    /// Has a code emailed that sets the account's password, making the account when there is none. Whether there was one is
    /// never said.
    /// </summary>
    Task SendPasswordCodeAsync(string email, CancellationToken ct);

    /// <summary>Sets the account's password with the code emailed for it, which signs every device out.</summary>
    Task SetPasswordAsync(string email, string code, string password, CancellationToken ct);

    /// <summary>
    /// Begins a sign-in with Google or Apple, which ends with the browser at this computer's own
    /// <c>/api/account/browser/back</c>, on the port and with the ticket given; with no port, at the phone's app.
    /// </summary>
    Task<BrowserSignIn> StartBrowserAsync(AccountProvider provider, int? port, string ticket, CancellationToken ct);

    /// <summary>Signs in with the answer the browser brought back, which works once, and only with the secret of its own beginning.</summary>
    Task<AccountSession> FinishBrowserAsync(string secret, string answer, CancellationToken ct);

    /// <summary>A pass for the person of this session; null once the session is over.</summary>
    Task<string?> PassAsync(string session, CancellationToken ct);

    /// <summary>Ends a session.</summary>
    Task EndSessionAsync(string session, CancellationToken ct);

    /// <summary>
    /// Signs a device in, and gives its key, unless the account is signed in on as many phones and tablets as it may be.
    /// The account keeps the first day its person accepted the terms of use, which <paramref name="accepted"/> tells it.
    /// </summary>
    Task<DeviceAdded> AddDeviceAsync(string pass, string id, string kind, string name, DateOnly? accepted, CancellationToken ct);

    /// <summary>The devices signed in, latest first; null when the pass opens nothing any more.</summary>
    Task<IReadOnlyList<AccountDevice>?> DevicesAsync(string pass, CancellationToken ct);

    /// <summary>Signs another device out; false when the pass opens nothing any more.</summary>
    Task<bool> RemoveDeviceAsync(string pass, string id, CancellationToken ct);

    /// <summary>Whether the person signed in lately enough to connect another sign-in; false too when the pass opens nothing any more.</summary>
    Task<bool> IsFreshAsync(string pass, CancellationToken ct);

    /// <summary>
    /// Connects the sign-in of the other pass to this one's account, so that both open it; an account it had of its own
    /// becomes this one, its devices signed out, unless it has a plan, which is refused. False when the person must sign in again first.
    /// </summary>
    Task<bool> ConnectAsync(string pass, string other, CancellationToken ct);

    /// <summary>What Apple gave for the person of this session, by which it can be told that they no longer sign in; null when they do not sign in with Apple. A secret.</summary>
    Task<string?> AppleTokenAsync(string session, CancellationToken ct);

    /// <summary>Deletes the account, and tells Apple by <paramref name="appleToken"/> when there is one.</summary>
    Task<AccountDeletion> DeleteAccountAsync(string pass, string? appleToken, CancellationToken ct);

    /// <summary>The account a device's key opens; null when it opens none any more.</summary>
    Task<AccountRead?> AccountAsync(string key, CancellationToken ct);

    /// <summary>Gives the account a purchase, which the server checks with its store; false when it is another account's.</summary>
    Task<bool> LinkAsync(string key, PurchaseProof purchase, CancellationToken ct);

    /// <summary>A pass with which one computer signs in to the account of this phone's or tablet's key, once and within minutes; null when the key opens nothing any more.</summary>
    Task<string?> ComputerPassAsync(string key, CancellationToken ct);

    /// <summary>Signs a computer in with that pass; null when it was used already, is too old, or the phone is no longer signed in.</summary>
    Task<ComputerAdded?> AddComputerAsync(string pass, string id, string name, DateOnly? accepted, CancellationToken ct);

    /// <summary>Signs out the device whose key this is.</summary>
    Task SignOutAsync(string key, CancellationToken ct);
}

/// <summary>Where the device keeps its sign-in: sealed by the system for this person alone, never in the database.</summary>
/// <remarks>Saving and forgetting throw <see cref="IOException"/> or <see cref="UnauthorizedAccessException"/> when the system refuses.</remarks>
public interface IAccountSecrets
{
    /// <summary>Whether the system has such a place.</summary>
    bool Available { get; }

    /// <summary>What was kept; null when there is nothing, or nothing that can still be opened.</summary>
    string? Read();

    /// <summary>Keeps it, in place of what was there.</summary>
    void Save(string secret);

    /// <summary>Forgets it. Nothing when there is none.</summary>
    void Forget();
}
