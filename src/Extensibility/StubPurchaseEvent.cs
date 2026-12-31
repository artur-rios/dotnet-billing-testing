namespace ArturRios.Billing.Testing;

/// <summary>
/// An event about a one-off purchase the kit asks a provider stub to build the body of, in neutral terms: the stub
/// writes it as its provider sends it, and the fixture's signer signs it.
/// </summary>
/// <remarks>
/// The stub chooses what the kit does not say: the event type its provider sends for a paid one-off purchase, and
/// every other field its provider's event carries, as a purchase of one unit has them, with an amount and a currency
/// its provider sells the product in. The purchase belongs to no subscription.
/// </remarks>
/// <param name="EventId">The provider's event id the body carries.</param>
/// <param name="PurchaseId">
/// The id of the purchase the event is about: the transaction, order or session its provider reports one by.
/// </param>
/// <param name="ProductCode">
/// The catalog product that was bought: the stub writes the provider id its fixture's settings map this code to.
/// </param>
/// <param name="OccurredAt">When the event happened: the kit's time, never the system clock's.</param>
public sealed record StubPurchaseEvent(string EventId, string PurchaseId, string ProductCode,
    DateTimeOffset OccurredAt)
{
    /// <summary>
    /// The app's reference the event carries back from the purchase's checkout; null for an event that carries none.
    /// The stub writes it exactly as given, where its provider's event carries the checkout's metadata, under the
    /// <see cref="ReferenceProofOptions.ReferenceField"/> of the options its fixture was registered with, and writes
    /// no such field when it is null.
    /// </summary>
    public string? Reference { get; init; }

    /// <summary>
    /// The reference's proof the event carries beside <see cref="Reference"/>; null for an event that carries none.
    /// The stub writes it exactly as given, a proof that does not verify and an empty one included, under the
    /// <see cref="ReferenceProofOptions.ProofField"/> of the options its fixture was registered with, and writes no
    /// such field when it is null.
    /// </summary>
    public string? Proof { get; init; }
}
