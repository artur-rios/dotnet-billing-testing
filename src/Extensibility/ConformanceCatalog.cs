namespace ArturRios.Billing.Testing;

/// <summary>
/// The catalog every check uses: a subscription plan with a monthly and a yearly cycle, a one-off product and a coupon.
/// A fixture maps these codes to its provider's own ids in the settings it gives.
/// </summary>
public sealed class ConformanceCatalog
{
    private ConformanceCatalog()
    {
    }

    /// <summary>The catalog.</summary>
    public static ConformanceCatalog Default { get; } = new();

    /// <summary>The plan's code, <c>kit-plan</c>.</summary>
    public string PlanCode => "kit-plan";

    /// <summary>The plan's cycles: monthly and yearly; the fixture maps the plan for both.</summary>
    public IReadOnlyList<BillingCycles> PlanCycles { get; } = [BillingCycles.Monthly, BillingCycles.Yearly];

    /// <summary>The one-off product's code, <c>kit-product</c>.</summary>
    public string ProductCode => "kit-product";

    /// <summary>The coupon's code, <c>kit-coupon</c>.</summary>
    public string CouponCode => "kit-coupon";
}
