namespace ArturRios.Billing.Testing;

/// <summary>One request the provider under test made to its stub, as the stub records it.</summary>
/// <param name="Operation">The operation the call served.</param>
public sealed record StubCall(ProviderOperations Operation)
{
    /// <summary>The idempotency key the provider's API would have seen, when the call carried one.</summary>
    public string? IdempotencyKey { get; init; }

    /// <summary>The customer email a checkout passed, when it passed one.</summary>
    public string? CustomerEmail { get; init; }

    /// <summary>The timing a subscription cancellation asked for.</summary>
    public SubscriptionCancellationTimings? CancellationTiming { get; init; }

    /// <summary>The reference the provider sent, when the call carried one.</summary>
    public string? Reference { get; init; }

    /// <summary>The reference proof the provider sent, when the call carried one.</summary>
    public string? Proof { get; init; }
}
