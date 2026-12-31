namespace ArturRios.Billing.Testing;

/// <summary>
/// What a sentinel value stands for: each kind of value the contract forbids in a log line and the kit makes itself.
/// </summary>
public enum SentinelKinds
{
    /// <summary>A customer's id at the provider.</summary>
    CustomerId,

    /// <summary>A subscription's id at the provider.</summary>
    SubscriptionId,

    /// <summary>A checkout's id at the provider.</summary>
    CheckoutId,

    /// <summary>A reference: what the app ties a checkout to, and reads back from its events.</summary>
    Reference,

    /// <summary>A key, such as the idempotency key of a call.</summary>
    Key,

    /// <summary>A secret, such as one a webhook is signed with.</summary>
    Secret
}
