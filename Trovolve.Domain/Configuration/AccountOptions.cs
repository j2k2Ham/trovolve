using System.Reflection;

namespace Trovolve.Domain.Configuration;

/// <summary>
/// Where people's Trovolve accounts are: the <c>Accounts</c> section of the settings. While either address is missing,
/// as in every build until accounts are ready for customers, Trovolve has no account to sign in to and shows none.
/// </summary>
public sealed class AccountOptions
{
    /// <summary>The settings' section these are read from.</summary>
    public const string Section = "Accounts";

    /// <summary>Neon Auth's address, which sends the codes and says who a person is.</summary>
    public string AuthUrl { get; set; } = string.Empty;

    /// <summary>The accounts server's address (<c>Trovolve.Accounts</c>), which keeps the devices signed in.</summary>
    public string ServerUrl { get; set; } = string.Empty;

    /// <summary>
    /// The addresses a phone's app was built with (<c>-p:TrovolveAccountsAuthUrl</c>, <c>-p:TrovolveAccountsServerUrl</c>), as
    /// a phone has no settings file. Built without them, as every build for others is until accounts are ready, it has none.
    /// </summary>
    /// <param name="said">What the app's assembly says of itself.</param>
    public static AccountOptions BuiltIn(IEnumerable<AssemblyMetadataAttribute> said)
    {
        var values = said.Where(a => a.Value is not null).ToLookup(a => a.Key, a => a.Value!);
        return new AccountOptions
        {
            AuthUrl = values[$"{Section}:{nameof(AuthUrl)}"].FirstOrDefault(string.Empty),
            ServerUrl = values[$"{Section}:{nameof(ServerUrl)}"].FirstOrDefault(string.Empty),
        };
    }

    /// <summary>Whether both addresses are given, each HTTPS or this machine's own.</summary>
    public bool Ready => Safe(AuthUrl) && Safe(ServerUrl);

    /// <summary>Whether an address is HTTPS, or this machine's own.</summary>
    public static bool Safe(string address)
        => Uri.TryCreate(address, UriKind.Absolute, out var to) && (to.Scheme == Uri.UriSchemeHttps || (to.Scheme == Uri.UriSchemeHttp && to.IsLoopback));
}
