namespace ArturRios.Billing.Testing;

/// <summary>The <c>ArturRios.Billing</c> business rules the provider checks enforce, as their failures name them.</summary>
internal static class ProviderRules
{
    public const string Result = "Core BR-01 (billing result)";

    public const string Rejected = "Core BR-02 (rejected)";

    public const string Unavailable = "Core BR-03 (unavailable)";

    public const string Reference = "Core BR-04 and BR-29 (reference)";

    public const string CheckoutProof = "Core BR-05 (reference proof on a checkout)";

    public const string ProvenReference = "Core BR-06 (reference reported only when proven)";

    public const string ProofOptions = "Core BR-07 (reference proof options)";

    public const string WebhookSignature = "Core BR-08 (webhook signature)";

    public const string WebhookHeaderNames = "Core BR-09 (webhook header names)";

    public const string WebhookReading = "Core BR-10 (webhook reading)";

    public const string SubscriptionState = "Core BR-11 and BR-12 (subscription state)";

    public const string ScheduledCancellation = "Core BR-12 (scheduled cancellation)";

    public const string UnreadableSubscription = "Core BR-13 (subscription that cannot be read)";

    public const string CanceledSubscription = "Core BR-13 (canceled subscription)";

    public const string CheckoutCancellation = "Core BR-14 (checkout cancellation)";

    public const string CheckoutState = "Core BR-15 (checkout state)";

    public const string Quantity = "Core BR-17 and BR-29 (quantity)";

    public const string Coupon = "Core BR-18 and BR-29 (coupon code)";

    public const string CheckoutStyle = "Core BR-19 (checkout style)";

    public const string PlanMap = "Core BR-20 and BR-29 (plan map)";

    public const string UnmappedProviderId = "Core BR-21 (provider id outside the plan map)";

    public const string Price = "Core BR-22 (price)";

    public const string SettingsPrefix = "Core BR-23 (settings prefix)";

    public const string Setting = "Core BR-24 (missing or wrong setting)";

    public const string BillingOff = "Core BR-25 (billing off)";

    public const string Name = "Core BR-26 (provider name)";

    public const string PriceCurrencies = "Core BR-42 (price currencies)";

    public const string IdempotencyKey = "Core BR-47 (idempotency key)";

    public const string CustomerEmail = "Core BR-48 (customer email)";

    public const string SubscriptionCancellation = "Core BR-49 (subscription cancellation)";
}
