using Trovolve.Domain.Services;
using Security;

namespace Trovolve.iOS;

/// <summary>
/// The sign-in to the person's Trovolve account in the iPhone's Keychain, readable once the iPhone has been unlocked after
/// it started, and never carried to another device by a backup, so each device signs in for itself. The Keychain outlives
/// the app: deleted and installed again, Trovolve is still signed in.
/// </summary>
internal sealed class KeychainAccountSecrets : IAccountSecrets
{
    /// <inheritdoc />
    public bool Available => true;

    /// <inheritdoc />
    public string? Read()
        => SecKeyChain.QueryAsRecord(Query(), out var status)?.ValueData is { } data && status == SecStatusCode.Success ? NSString.FromData(data, NSStringEncoding.UTF8)?.ToString() : null;

    /// <inheritdoc />
    public void Save(string secret)
    {
        // Replaced whole: one sign-in at a time.
        SecKeyChain.Remove(Query());
        var record = Query();
        record.ValueData = NSData.FromString(secret, NSStringEncoding.UTF8);
        record.Accessible = SecAccessible.AfterFirstUnlockThisDeviceOnly;
        var status = SecKeyChain.Add(record);
        if (status != SecStatusCode.Success) throw new IOException($"The iPhone's Keychain would not keep the sign-in ({status}).");
    }

    /// <inheritdoc />
    public void Forget()
    {
        var status = SecKeyChain.Remove(Query());
        if (status is not (SecStatusCode.Success or SecStatusCode.ItemNotFound)) throw new IOException($"The iPhone's Keychain would not forget the sign-in ({status}).");
    }

    private static SecRecord Query() => new(SecKind.GenericPassword) { Service = "com.lostcreekforge.trovolve.account", Account = "sign-in" };
}
