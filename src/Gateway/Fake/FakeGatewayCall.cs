namespace ArturRios.Billing.Testing;

/// <summary>One call a <see cref="FakePaymentGateway"/> received.</summary>
/// <param name="Operation">The operation called.</param>
/// <param name="Request">The request the call carried: the request record, the id or token it named, or null.</param>
/// <param name="IdempotencyKey">The call's idempotency key, when it carried one.</param>
/// <param name="ReachedCompany">
/// Whether the call would have reached the company: false when the fake refused it as a gateway package refuses before
/// calling (a request <c>GatewayRequestValidator</c> refuses, or a card issued in Brazil charged outside BRL), and for
/// reading a notification.
/// </param>
/// <param name="MovedMoney">
/// Whether the call made a payment or a refund: false for a declined or failed call, and for a repeat of an idempotency
/// key already used for the operation.
/// </param>
public sealed record FakeGatewayCall(
    GatewayOperations Operation,
    object? Request,
    string? IdempotencyKey,
    bool ReachedCompany,
    bool MovedMoney);
