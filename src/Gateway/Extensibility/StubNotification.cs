using ArturRios.Billing.Gateway;

namespace ArturRios.Billing.Testing;

/// <summary>
/// A notification the kit asks a gateway stub to build the body of, in neutral terms: the stub writes it as its company
/// sends it, and the fixture's signer signs it.
/// </summary>
/// <param name="Kind">The company's notification kind: a declared kind, or the declared unmapped one.</param>
/// <param name="EventId">The company's event id the body carries.</param>
/// <param name="ObjectId">
/// The id of the object the event names: the payment, the refund, the disputed payment, the card confirmation or the
/// saved method.
/// </param>
/// <param name="OccurredAt">When the event happened.</param>
public sealed record StubNotification(string Kind, string EventId, string ObjectId, DateTimeOffset OccurredAt)
{
    /// <summary>The reference the object carries, when the kit set one.</summary>
    public string? Reference { get; init; }

    /// <summary>The dispute's own id, for a dispute kind.</summary>
    public string? DisputeId { get; init; }

    /// <summary>How the dispute ended, for the kind mapped to DisputeClosed: the body says it as the company does.</summary>
    public GatewayDisputeOutcomes? DisputeOutcome { get; init; }
}
