namespace Trovolve.Domain.Repositories;

/// <summary>A phone or computer this one has been paired with, and the secret the two share since.</summary>
/// <param name="Id">The other device's own id.</param>
/// <param name="Name">What the other device is called, to show the person.</param>
/// <param name="Key">The secret the two devices share, from which each connection's keys are made.</param>
/// <param name="Account">On a computer: the Trovolve account it and this phone were both signed in to, by the id stores know it by; null when they were not.</param>
/// <param name="MaySignIn">
/// On a computer: the phone may still sign it in when they next connect, to <paramref name="Account"/> alone when that is
/// named. Not once the computer has been signed in since they were paired, so that one signed out on purpose stays so.
/// </param>
public sealed record PairedDevice(string Id, string Name, byte[] Key, string? Account = null, bool MaySignIn = false);

/// <summary>The devices this one has been paired with to send photos between them, and its own id among them.</summary>
public interface IPairingStore
{
    /// <summary>This device's own id, made once and kept.</summary>
    Task<string> SelfIdAsync(CancellationToken ct);

    /// <summary>What the person named this device, as others show it; null until they named it.</summary>
    Task<string?> SelfNameAsync(CancellationToken ct);

    /// <summary>Keeps what the person named this device.</summary>
    Task SaveSelfNameAsync(string name, CancellationToken ct);

    /// <summary>The pairing with a device, or null when this one has never been paired with it.</summary>
    Task<PairedDevice?> GetAsync(string id, CancellationToken ct);

    /// <summary>Keeps a pairing, noting when it was made, in place of any earlier one with the same device.</summary>
    Task SaveAsync(PairedDevice device, CancellationToken ct);

    /// <summary>Forgets the pairing with a device, as the person asked: it must be paired afresh to connect again. Nothing when there is none.</summary>
    Task ForgetAsync(string id, CancellationToken ct);

    /// <summary>Changes only what a pairing says of the account (<see cref="PairedDevice.Account"/>, <see cref="PairedDevice.MaySignIn"/>). Nothing when there is no such pairing.</summary>
    Task KeepAccountAsync(string id, string? account, bool maySignIn, CancellationToken ct);

    /// <summary>This device was signed in to an account: no paired device may sign it in any more, and of those known to share an account only the ones on <paramref name="account"/> still do. Null when it is not known which account it is.</summary>
    Task SignedInAsync(string? account, CancellationToken ct);

    /// <summary>This device was signed out as the phone that signed it in was forgotten: those that share its account may sign it in again.</summary>
    Task LetSharersSignInAsync(CancellationToken ct);
}
