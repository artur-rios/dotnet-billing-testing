namespace ArturRios.Billing.Testing;

/// <summary>One request the gateway under test made to its stub, as the stub records it.</summary>
/// <param name="Operation">The operation the call served.</param>
public sealed record GatewayStubCall(GatewayOperations Operation)
{
    /// <summary>The idempotency key the company would have seen, when the call carried one.</summary>
    public string? IdempotencyKey { get; init; }

    /// <summary>Whether money would have moved at the company: a charge or a refund it received.</summary>
    public bool MovedMoney { get; init; }
}
