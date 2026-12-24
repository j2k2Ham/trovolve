using Trovolve.Domain.Entities;
using Trovolve.Domain.Services;

namespace Trovolve.Domain.ValueObjects;

/// <summary>What Trovolve sells in the App Store and Google Play, by the stores' ids, and the plan bought with each.</summary>
public static class PlanProducts
{
    /// <summary>Pro, paid every year, with a seven-day free trial.</summary>
    public const string Yearly = "trovolve.pro.yearly";

    /// <summary>Pro, paid every month.</summary>
    public const string Monthly = "trovolve.pro.monthly";

    /// <summary>Pro for up to six people, paid every year.</summary>
    public const string Family = "trovolve.family.yearly";

    /// <summary>Pro for up to six people, paid every month.</summary>
    public const string FamilyMonthly = "trovolve.family.monthly";

    /// <summary>Every one of them, in the order they are offered.</summary>
    public static IReadOnlyList<string> All { get; } = [Yearly, Monthly, Family, FamilyMonthly];

    /// <summary>The store's id for a kind of plan; null for <see cref="PlanKind.None"/>, which is not sold.</summary>
    public static string? IdOf(PlanKind kind) => kind switch
    {
        PlanKind.Yearly => Yearly,
        PlanKind.Monthly => Monthly,
        PlanKind.Family => Family,
        PlanKind.FamilyMonthly => FamilyMonthly,
        _ => null,
    };

    /// <summary>The kind of plan a store's id buys; <see cref="PlanKind.None"/> for an id that is not Trovolve's.</summary>
    public static PlanKind KindOf(string productId) => productId switch
    {
        Yearly => PlanKind.Yearly,
        Monthly => PlanKind.Monthly,
        Family => PlanKind.Family,
        FamilyMonthly => PlanKind.FamilyMonthly,
        _ => PlanKind.None,
    };

    /// <summary>
    /// The plan someone has from what they bought: the widest of those still standing at <paramref name="now"/> (Family,
    /// then Pro, the yearly of each before the monthly), or the free plan when none is.
    /// </summary>
    public static Entitlement PlanFrom(IEnumerable<StorePurchase> purchases, DateTimeOffset now)
    {
        var best = purchases
            .Select(p => (Purchase: p, Kind: KindOf(p.ProductId)))
            .Where(p => p.Kind != PlanKind.None && (p.Purchase.Expires is null || p.Purchase.Expires > now))
            .OrderByDescending(p => Rank(p.Kind))
            .FirstOrDefault();
        if (best.Purchase is null) return Entitlement.Free;
        var tier = best.Kind.IsFamily() ? PlanTier.Family : best.Purchase.Trial ? PlanTier.Trial : PlanTier.Pro;
        return new Entitlement(tier, best.Kind, best.Purchase.Bought, best.Purchase.Expires, Renews: best.Purchase.Renews);
    }

    // Family covers the most, then the longest subscription.
    private static int Rank(PlanKind kind) => kind switch
    {
        PlanKind.Family => 4,
        PlanKind.FamilyMonthly => 3,
        PlanKind.Yearly => 2,
        _ => 1,
    };
}
