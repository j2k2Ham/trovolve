namespace Trovolve.Domain.Entities;

/// <summary>Which of Trovolve's plans someone has.</summary>
public enum PlanTier
{
    /// <summary>The free plan: everything but the Pro features, with a limit on removals each day.</summary>
    Free,
    /// <summary>Pro for the days of a free trial, which then renews as the yearly plan unless cancelled.</summary>
    Trial,
    /// <summary>Pro, bought.</summary>
    Pro,
    /// <summary>Pro for up to six people.</summary>
    Family,
}

/// <summary>What was bought: how Pro is paid for.</summary>
public enum PlanKind
{
    /// <summary>Nothing was bought.</summary>
    None,
    /// <summary>Pro, paid every year; the first seven days are a free trial.</summary>
    Yearly,
    /// <summary>Pro, paid every month.</summary>
    Monthly,
    /// <summary>Pro for up to six people, paid every year.</summary>
    Family,
    /// <summary>Pro for up to six people, paid every month.</summary>
    FamilyMonthly,
}

/// <summary>What is asked of a <see cref="PlanKind"/>.</summary>
public static class PlanKinds
{
    /// <summary>The plan is paid every month, not every year.</summary>
    public static bool PaidMonthly(this PlanKind kind) => kind is PlanKind.Monthly or PlanKind.FamilyMonthly;

    /// <summary>The plan is Family, however it is paid for.</summary>
    public static bool IsFamily(this PlanKind kind) => kind is PlanKind.Family or PlanKind.FamilyMonthly;
}

/// <summary>The plan someone has, and until when.</summary>
/// <param name="Tier">Which plan.</param>
/// <param name="Kind">How it is paid for; <see cref="PlanKind.None"/> on the free plan.</param>
/// <param name="Started">When the plan, or its trial, began, when the store says.</param>
/// <param name="Until">When it renews, or a trial ends; null when it never does (the free plan).</param>
/// <param name="SharedBy">The phone that told this computer of the plan; null on the device that bought it.</param>
/// <param name="Renews">It renews at <paramref name="Until"/>; false once cancelled, so that Pro ends then.</param>
public sealed record Entitlement(PlanTier Tier, PlanKind Kind, DateTimeOffset? Started = null, DateTimeOffset? Until = null, string? SharedBy = null, bool Renews = true)
{
    /// <summary>The free plan.</summary>
    public static Entitlement Free { get; } = new(PlanTier.Free, PlanKind.None);

    /// <summary>The plan has the Pro features: a trial, Pro or Family.</summary>
    public bool Pro => Tier != PlanTier.Free;

    /// <summary>The plan still stands at <paramref name="now"/>: it is free, or it has no end, or its end has not come.</summary>
    public bool StandsAt(DateTimeOffset now) => Until is not { } end || end > now;

    /// <summary>Pro that ends at <see cref="Until"/> rather than renewing: a trial or subscription the person cancelled.</summary>
    public bool Ending => Pro && !Renews && Until is not null;
}

/// <summary>The plan of a Trovolve account.</summary>
/// <param name="Plan">The plan; of no kind when it was given and not bought.</param>
/// <param name="BoughtIn">The store it was bought in: "App Store" or "Google Play"; null when it was given.</param>
public sealed record BoughtPlan(Entitlement Plan, string? BoughtIn);

/// <summary>The account's plan as its server last said it, kept on this device.</summary>
/// <param name="For">A mark of the sign-in it was asked with: it counts for no other.</param>
/// <param name="StoreId">What the stores are told the account is called.</param>
/// <param name="Plan">The plan; null when the account had none.</param>
public sealed record KeptAccountPlan(string For, string StoreId, BoughtPlan? Plan);
