namespace ArturRios.Billing.Testing;

/// <summary>The <c>ArturRios.Billing</c> business rules the provider checks enforce, as their failures name them.</summary>
internal static class ProviderRules
{
    public const string Result = "Core BR-01 (billing result)";

    public const string Rejected = "Core BR-02 (rejected)";

    public const string Unavailable = "Core BR-03 (unavailable)";

    public const string Reference = "Core BR-04 and BR-29 (reference)";

    public const string UnreadableSubscription = "Core BR-13 (subscription that cannot be read)";

    public const string CheckoutCancellation = "Core BR-14 (checkout cancellation)";

    public const string CheckoutState = "Core BR-15 (checkout state)";

    public const string Quantity = "Core BR-17 and BR-29 (quantity)";

    public const string Coupon = "Core BR-18 and BR-29 (coupon code)";

    public const string CheckoutStyle = "Core BR-19 (checkout style)";

    public const string PlanMap = "Core BR-20 and BR-29 (plan map)";

    public const string IdempotencyKey = "Core BR-47 (idempotency key)";

    public const string CustomerEmail = "Core BR-48 (customer email)";
}
