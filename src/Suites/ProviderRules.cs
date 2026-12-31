namespace ArturRios.Billing.Testing;

/// <summary>The <c>ArturRios.Billing</c> business rules the provider checks enforce, as their failures name them.</summary>
internal static class ProviderRules
{
    public const string Result = "Core BR-01 (billing result)";

    public const string Rejected = "Core BR-02 (rejected)";

    public const string Unavailable = "Core BR-03 (unavailable)";

    public const string UnreadableSubscription = "Core BR-13 (subscription that cannot be read)";

    public const string IdempotencyKey = "Core BR-47 (idempotency key)";
}
