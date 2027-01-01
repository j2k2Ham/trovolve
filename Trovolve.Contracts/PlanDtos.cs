using System.Text.Json.Serialization;

namespace Trovolve.Contracts.Plans;

/// <summary>The plan the person has, how many removals are left today, and the plans for sale.</summary>
public sealed class PlanDto
{
    /// <summary>Which plan: "free", "trial", "pro" or "family".</summary>
    [JsonPropertyName("tier")] public string Tier { get; init; } = "free";
    /// <summary>How it is paid for: "yearly", "monthly", "family" (paid every year) or "familyMonthly"; null on the free plan.</summary>
    [JsonPropertyName("kind")] public string? Kind { get; init; }
    /// <summary>When the plan, or its trial, began (ISO 8601), when known.</summary>
    [JsonPropertyName("started")] public string? Started { get; init; }
    /// <summary>When it renews or a trial ends (ISO 8601); null when it never does.</summary>
    [JsonPropertyName("until")] public string? Until { get; init; }
    /// <summary>It renews at <see cref="Until"/>; false once the trial or subscription was cancelled, so that Pro ends then.</summary>
    [JsonPropertyName("renews")] public bool Renews { get; init; } = true;
    /// <summary>The plan was cancelled since this device saw it renew, and the person has not been told: the page tells them, then says so (POST plan/cancelled/told).</summary>
    [JsonPropertyName("tellCancelled")] public bool TellCancelled { get; init; }
    /// <summary>The phone that told this computer of the plan; null on the device that bought it, and on the free plan.</summary>
    [JsonPropertyName("sharedBy")] public string? SharedBy { get; init; }
    /// <summary>The store plans are bought in: "App Store" or "Google Play"; null on a computer, which has none.</summary>
    [JsonPropertyName("store")] public string? Store { get; init; }
    /// <summary>The store this plan was bought in: "App Store" or "Google Play"; null on the free plan, and when it was given or shared by a phone.</summary>
    [JsonPropertyName("boughtIn")] public string? BoughtIn { get; init; }
    /// <summary>Why a plan bought in this phone's store is not on: "signIn" (not signed in) "otherAccount" (it belongs to another Trovolve account) or "account" (the account could not be asked yet); null otherwise.</summary>
    [JsonPropertyName("waits")] public string? Waits { get; init; }
    /// <summary>How many photos and videos the free plan removes each day.</summary>
    [JsonPropertyName("removalsPerDay")] public int RemovalsPerDay { get; init; }
    /// <summary>How many photos and videos the free plan backs up each day, a Live Photo as one.</summary>
    [JsonPropertyName("backupsPerDay")] public int BackupsPerDay { get; init; }
    /// <summary>How many days before a free trial ends its reminder comes.</summary>
    [JsonPropertyName("trialReminderDays")] public int TrialReminderDays { get; init; }
    /// <summary>How many days before the monthly plan renews its reminder comes, from product.json.</summary>
    [JsonPropertyName("monthlyReminderDays")] public int MonthlyReminderDays { get; init; }
    /// <summary>How many days before a yearly plan, Pro or Family, renews its reminder comes, from product.json.</summary>
    [JsonPropertyName("yearlyReminderDays")] public int YearlyReminderDays { get; init; }
    /// <summary>How many were removed today, while on the free plan.</summary>
    [JsonPropertyName("removedToday")] public int RemovedToday { get; init; }
    /// <summary>How many more can be removed today; null when the plan has no limit.</summary>
    [JsonPropertyName("leftToday")] public int? LeftToday { get; init; }
    /// <summary>The plans for sale, with the store's prices; empty on a computer, or when the store has not answered.</summary>
    [JsonPropertyName("offers")] public IReadOnlyList<PlanOfferDto> Offers { get; init; } = [];
    /// <summary>What every plan is listed at, from product.json, for the page to show while <see cref="Offers"/> is empty; nothing can be bought at them.</summary>
    [JsonPropertyName("listPrices")] public IReadOnlyList<PlanOfferDto> ListPrices { get; init; } = [];
    /// <summary>
    /// In a development build, the plan chosen for testing: "asBought", "free", "trial", "monthly", "yearly", "trialCancelled" or "monthlyCancelled".
    /// Null in any other build, which offers none.
    /// </summary>
    [JsonPropertyName("testPlan")] public string? TestPlan { get; init; }
}

/// <summary>A plan for sale, priced as the store says.</summary>
public sealed class PlanOfferDto
{
    /// <summary>The plan: "yearly", "monthly", "family" (paid every year) or "familyMonthly".</summary>
    [JsonPropertyName("kind")] public string Kind { get; init; } = string.Empty;
    /// <summary>The price as the store writes it, such as "$29.99".</summary>
    [JsonPropertyName("price")] public string Price { get; init; } = string.Empty;
    /// <summary>The price as a number, in <see cref="Currency"/>.</summary>
    [JsonPropertyName("amount")] public decimal Amount { get; init; }
    /// <summary>The currency's ISO 4217 code, such as "USD".</summary>
    [JsonPropertyName("currency")] public string Currency { get; init; } = string.Empty;
}

/// <summary>A plan to test as, in a development build.</summary>
public sealed class PlanTestRequest
{
    /// <summary>The plan: "asBought", "free", "trial", "monthly", "yearly", "trialCancelled" or "monthlyCancelled".</summary>
    [JsonPropertyName("plan")] public string Plan { get; init; } = string.Empty;
}

/// <summary>A plan to buy.</summary>
public sealed class PlanBuyRequest
{
    /// <summary>The plan: "yearly", "monthly", "family" (paid every year) or "familyMonthly".</summary>
    [JsonPropertyName("kind")] public string Kind { get; init; } = string.Empty;
}

/// <summary>How buying a plan ended, and the plan then.</summary>
public sealed class PlanBuyResultDto
{
    /// <summary>
    /// "bought"; "cancelled" (the store's sheet was put away); "pending" (waiting for a parent to agree, or a payment to
    /// clear); "signIn" (nothing was asked of the store, as the person must sign in first); "waiting" (bought, but the account
    /// could not be told yet); or "otherAccount" (it belongs to another Trovolve account).
    /// </summary>
    [JsonPropertyName("outcome")] public string Outcome { get; init; } = string.Empty;
    /// <summary>The plan once the store has answered.</summary>
    [JsonPropertyName("plan")] public PlanDto Plan { get; init; } = new();
}

/// <summary>Whether the person has accepted the note asking them to keep a backup, and with it the terms of use.</summary>
public sealed class TermsDto
{
    /// <summary>The day it was accepted ("2026-11-23"), here or on a device paired with this one; null when it has not been.</summary>
    [JsonPropertyName("accepted")] public string? Accepted { get; init; }
}
