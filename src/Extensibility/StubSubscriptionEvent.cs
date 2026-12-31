namespace ArturRios.Billing.Testing;

/// <summary>
/// An event about a subscription the kit asks a provider stub to build the body of, in neutral terms: the stub writes
/// it as its provider sends it, and the fixture's signer signs it.
/// </summary>
/// <remarks>
/// The stub chooses what the kit does not say: the event type its provider sends for a subscription in that status,
/// and every other field its provider's event carries, as a subscription for one seat has them.
/// </remarks>
/// <param name="EventId">The provider's event id the body carries.</param>
/// <param name="SubscriptionId">The id of the subscription the event is about.</param>
/// <param name="RawStatus">
/// The subscription's status, which the stub writes exactly as given, documented by its provider or not: the kit also
/// sends a status of its own making, to see it read as Unknown.
/// </param>
/// <param name="OccurredAt">When the event happened: the kit's time, never the system clock's.</param>
public sealed record StubSubscriptionEvent(string EventId, string SubscriptionId, string RawStatus,
    DateTimeOffset OccurredAt)
{
    /// <summary>
    /// The catalog plan the subscription is to: the stub writes the provider id its fixture's settings map this code
    /// and <see cref="Cycle"/> to. Null for a subscription to something the plan map does not hold: the stub then
    /// writes a provider id of its own that its fixture's settings map to nothing.
    /// </summary>
    public string? PlanCode { get; init; }

    /// <summary>The cycle of the catalog plan the subscription is to; null when <see cref="PlanCode"/> is.</summary>
    public BillingCycles? Cycle { get; init; }

    /// <summary>
    /// When the subscription is scheduled to cancel, a whole number of seconds; null for one that is not. The stub
    /// writes it as its provider says a subscription is set to cancel at the end of its period, which ends then.
    /// </summary>
    public DateTimeOffset? CancelsAt { get; init; }
}
