namespace ArturRios.Billing.Testing;

/// <summary>One request the provider under test made to its stub, as the stub records it.</summary>
/// <param name="Operation">The operation the call served.</param>
public sealed record StubCall(ProviderOperations Operation)
{
    /// <summary>The idempotency key the provider's API would have seen, when the call carried one.</summary>
    public string? IdempotencyKey { get; init; }

    /// <summary>The customer email a checkout passed, when it passed one.</summary>
    /// <remarks>
    /// The stub reports it on the <see cref="ProviderOperations.CreateCheckout"/> call, also where its provider's API
    /// takes the email in a request of its own, such as one that finds or creates the customer before the checkout.
    /// </remarks>
    public string? CustomerEmail { get; init; }

    /// <summary>The timing a subscription cancellation asked for.</summary>
    /// <remarks>
    /// The stub reports it on the <see cref="ProviderOperations.CancelSubscription"/> call, read from the request as
    /// its provider's API takes it: at once, or at the end of the period. Null when the request does not say.
    /// </remarks>
    public SubscriptionCancellationTimings? CancellationTiming { get; init; }

    /// <summary>The reference the provider sent, when the call carried one.</summary>
    /// <remarks>
    /// The stub reports it on the <see cref="ProviderOperations.CreateCheckout"/> call, exactly as the request carries
    /// it where its provider's API takes a checkout's metadata, under the
    /// <see cref="ReferenceProofOptions.ReferenceField"/> of the options its fixture was registered with. Null when
    /// the request has no such field.
    /// </remarks>
    public string? Reference { get; init; }

    /// <summary>The reference proof the provider sent, when the call carried one.</summary>
    /// <remarks>
    /// The stub reports it on the <see cref="ProviderOperations.CreateCheckout"/> call, exactly as the request carries
    /// it beside the reference, under the <see cref="ReferenceProofOptions.ProofField"/> of the options its fixture
    /// was registered with. Null when the request has no such field. The stub does not verify it: the kit does.
    /// </remarks>
    public string? Proof { get; init; }
}
