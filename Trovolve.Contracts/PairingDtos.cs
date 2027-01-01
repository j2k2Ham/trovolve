using System.Text.Json.Serialization;

namespace Trovolve.Contracts.Transfer;

/// <summary>Where pairing a phone with a computer has got to, on whichever of the two answers.</summary>
public sealed class PairingStateDto
{
    /// <summary>
    /// On a computer: "idle", "waiting", "comparing", "choosing", "paired" or "failed". On a phone: "idle", "scanning", "finding",
    /// "connecting", "comparing", "choosing", "paired" or "failed".
    /// </summary>
    [JsonPropertyName("stage")] public string Stage { get; init; } = "idle";
    /// <summary>On a computer while waiting: the QR code's text.</summary>
    [JsonPropertyName("link")] public string? Link { get; init; }
    /// <summary>On a computer while waiting: the six digits to type on the phone.</summary>
    [JsonPropertyName("code")] public string? Code { get; init; }
    /// <summary>On a computer while waiting: when the code and the QR code change (ISO 8601).</summary>
    [JsonPropertyName("expires")] public string? Expires { get; init; }
    /// <summary>While comparing: the number to compare with the other's, "482 917".</summary>
    [JsonPropertyName("check")] public string? Check { get; init; }
    /// <summary>The other device: the phone on a computer, the computer on a phone.</summary>
    [JsonPropertyName("other")] public string? Other { get; init; }
    /// <summary>On a phone once paired: where the computer puts what it backs up.</summary>
    [JsonPropertyName("folder")] public string? Folder { get; init; }
    /// <summary>Why pairing stopped.</summary>
    [JsonPropertyName("problem")] public string? Problem { get; init; }
    /// <summary>On a computer: what it is called, as phones show it.</summary>
    [JsonPropertyName("name")] public string? Name { get; init; }
    /// <summary>On a computer while choosing: the phone is on another account, and the person says which this computer is to use.</summary>
    [JsonPropertyName("question")] public AccountQuestionDto? Question { get; init; }
    /// <summary>Once paired: the email the phone signed the computer in with just now; null when it did not.</summary>
    [JsonPropertyName("signedInAs")] public string? SignedInAs { get; init; }
}

/// <summary>The two accounts to choose between.</summary>
public sealed class AccountQuestionDto
{
    /// <summary>The email the computer is signed in with.</summary>
    [JsonPropertyName("computer")] public string Computer { get; init; } = string.Empty;
    /// <summary>The email the phone is signed in with.</summary>
    [JsonPropertyName("phone")] public string Phone { get; init; } = string.Empty;
    /// <summary>Switching to the phone's account would end Pro on the computer.</summary>
    [JsonPropertyName("losesPro")] public bool LosesPro { get; init; }
}

/// <summary>Which account the computer is to use.</summary>
public sealed class PairingAccountRequest
{
    /// <summary>"switch" to the phone's account, "keep" the computer's and pair, or "no": pair nothing.</summary>
    [JsonPropertyName("choice")] public string Choice { get; init; } = string.Empty;
}

/// <summary>A name for this computer, as phones show it.</summary>
public sealed class ComputerNameRequest
{
    /// <summary>The name.</summary>
    [JsonPropertyName("name")] public string Name { get; init; } = string.Empty;
}

/// <summary>The code typed on the phone.</summary>
public sealed class PairingCodeRequest
{
    /// <summary>The six digits the computer shows.</summary>
    [JsonPropertyName("code")] public string Code { get; init; } = string.Empty;
}
