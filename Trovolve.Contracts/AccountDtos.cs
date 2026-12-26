using System.Text.Json.Serialization;

namespace Trovolve.Contracts.Accounts;

/// <summary>The person's Trovolve account on this device.</summary>
public sealed class AccountDto
{
    /// <summary>Whether there are accounts to sign in to here; while not, the page shows none.</summary>
    [JsonPropertyName("available")] public bool Available { get; init; }
    /// <summary>The email this device is signed in with; null when it is not.</summary>
    [JsonPropertyName("email")] public string? Email { get; init; }
    /// <summary>This device was signed out from another, and the person has not been told of it yet; left out otherwise.</summary>
    [JsonPropertyName("endedElsewhere"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool EndedElsewhere { get; init; }
    /// <summary>The phones and tablets the account is signed in on already, when the person proved who they are but one must be signed out before this device is signed in; left out otherwise.</summary>
    [JsonPropertyName("full"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<AccountDeviceDto>? Full { get; init; }
}

/// <summary>Signs a phone or tablet out of a full account, to sign this device in instead.</summary>
public sealed class AccountRoomRequest
{
    /// <summary>The id of the one to sign out.</summary>
    [JsonPropertyName("id")] public string Id { get; init; } = string.Empty;
}

/// <summary>Asks for a sign-in code.</summary>
public sealed class AccountCodeRequest
{
    /// <summary>Where to send it.</summary>
    [JsonPropertyName("email")] public string Email { get; init; } = string.Empty;
}

/// <summary>Signs in with an emailed code.</summary>
public sealed class AccountSignInRequest
{
    /// <summary>The address the code was sent to.</summary>
    [JsonPropertyName("email")] public string Email { get; init; } = string.Empty;
    /// <summary>The code, spaces and all.</summary>
    [JsonPropertyName("code")] public string Code { get; init; } = string.Empty;
}

/// <summary>Signs in with the account's password.</summary>
public sealed class AccountPasswordRequest
{
    /// <summary>The account's address.</summary>
    [JsonPropertyName("email")] public string Email { get; init; } = string.Empty;
    /// <summary>The password, exactly as typed.</summary>
    [JsonPropertyName("password")] public string Password { get; init; } = string.Empty;
}

/// <summary>Sets the account's password with the code emailed for it.</summary>
public sealed class AccountNewPasswordRequest
{
    /// <summary>The address the code was sent to.</summary>
    [JsonPropertyName("email")] public string Email { get; init; } = string.Empty;
    /// <summary>The code, spaces and all.</summary>
    [JsonPropertyName("code")] public string Code { get; init; } = string.Empty;
    /// <summary>The password to set, exactly as typed.</summary>
    [JsonPropertyName("password")] public string Password { get; init; } = string.Empty;
}

/// <summary>Begins a sign-in in the browser.</summary>
public sealed class AccountBrowserRequest
{
    /// <summary>"google" or "apple".</summary>
    [JsonPropertyName("provider")] public string Provider { get; init; } = string.Empty;
    /// <summary>Connects it to the account this device is signed in to, rather than signing the device in.</summary>
    [JsonPropertyName("connect")] public bool Connect { get; init; }
}

/// <summary>The latest sign-in in the browser.</summary>
public sealed class AccountBrowserDto
{
    /// <summary>"waiting" while the person is at Google or Apple, "done" once this device is signed in or the sign-in connected, "failed", "closed" when the person closed the phone's sign-in page, or "signInAgain" when the person must sign in here again before connecting one.</summary>
    [JsonPropertyName("state")] public string State { get; init; } = string.Empty;
    /// <summary>Where the browser goes to sign in; null once it is over, and on a phone, which opens the page itself.</summary>
    [JsonPropertyName("url")] public string? Url { get; init; }
    /// <summary>Why it failed, for the person to read; null when it has not.</summary>
    [JsonPropertyName("problem")] public string? Problem { get; init; }
}

/// <summary>This device signed out.</summary>
public sealed class AccountSignedOutDto
{
    /// <summary>Whether the account was told. Not told, it lists this device until it is removed there.</summary>
    [JsonPropertyName("told")] public bool Told { get; init; }
}

/// <summary>What came of deleting the account.</summary>
public sealed class AccountDeletedDto
{
    /// <summary>"done", "signInAgain" when the person must sign in again first, or "signedOut" when this device no longer is signed in.</summary>
    [JsonPropertyName("state")] public string State { get; init; } = string.Empty;
    /// <summary>Whether Apple still lists Trovolve among the person's apps, until they remove it there.</summary>
    [JsonPropertyName("appleLeft")] public bool AppleLeft { get; init; }
}

/// <summary>A device signed in to the account.</summary>
public sealed class AccountDeviceDto
{
    /// <summary>What to name it by when removing it.</summary>
    [JsonPropertyName("id")] public string Id { get; init; } = string.Empty;
    /// <summary>"phone", "tablet" or "computer".</summary>
    [JsonPropertyName("kind")] public string Kind { get; init; } = string.Empty;
    /// <summary>What its person calls it.</summary>
    [JsonPropertyName("name")] public string Name { get; init; } = string.Empty;
    /// <summary>When it last asked for the account.</summary>
    [JsonPropertyName("seenAt")] public DateTimeOffset SeenAt { get; init; }
    /// <summary>Whether it is the device answering.</summary>
    [JsonPropertyName("thisOne")] public bool ThisOne { get; init; }
}

/// <summary>One of the sign-ins that open the account.</summary>
public sealed class AccountSignInDto
{
    /// <summary>Its address.</summary>
    [JsonPropertyName("email")] public string Email { get; init; } = string.Empty;
    /// <summary>Whether it has a password.</summary>
    [JsonPropertyName("password")] public bool Password { get; init; }
    /// <summary>Whether a Google Account opens it.</summary>
    [JsonPropertyName("google")] public bool Google { get; init; }
    /// <summary>Whether an Apple Account opens it.</summary>
    [JsonPropertyName("apple")] public bool Apple { get; init; }
}

/// <summary>The devices signed in, or why they are not said.</summary>
public sealed class AccountDevicesDto
{
    /// <summary>"done", "signInAgain" when the person must sign in again first, or "signedOut" when this device no longer is signed in.</summary>
    [JsonPropertyName("state")] public string State { get; init; } = string.Empty;
    /// <summary>Whether the account has a password, and so is sent no sign-in codes; null when that was not asked, or this device is signed in to none.</summary>
    [JsonPropertyName("hasPassword")] public bool? HasPassword { get; init; }
    /// <summary>Every sign-in that opens the account, the first joined first; empty when hasPassword is null.</summary>
    [JsonPropertyName("signIns")] public IReadOnlyList<AccountSignInDto> SignIns { get; init; } = [];
    /// <summary>The devices, latest first; empty unless done.</summary>
    [JsonPropertyName("devices")] public IReadOnlyList<AccountDeviceDto> Devices { get; init; } = [];
}
