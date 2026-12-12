namespace ArturRios.Billing.Testing;

/// <summary>
/// A company's stubbed API, behind the kit's interface. The gateway package keeps its own stub, which knows its
/// company's wire format; the kit programs it only with neutral <see cref="GatewayStubAnswer"/>s and reads back the calls
/// it received.
/// </summary>
/// <remarks>
/// A stub may be built on <see cref="ProgrammableHttpHandler"/>. Every request the gateway under test makes must reach
/// it: a request that goes around it fails the check (the kit's stubs-only rule).
/// </remarks>
public interface IPaymentGatewayStub
{
    /// <summary>The calls the stub received, in the order they arrived.</summary>
    IReadOnlyList<GatewayStubCall> Calls { get; }

    /// <summary>
    /// Queues an answer for the next call of an operation; answers queued for the same operation are given in order.
    /// </summary>
    /// <param name="operation">The operation whose next call gets the answer.</param>
    /// <param name="answer">What the stub does on that call.</param>
    void Answer(GatewayOperations operation, GatewayStubAnswer answer);

    /// <summary>Makes the card an entry token or a method token names issued in a country.</summary>
    /// <param name="token">The entry token or method token.</param>
    /// <param name="country">The issuing country, as an ISO 3166-1 alpha-2 code such as <c>BR</c>.</param>
    void SetIssuerCountry(string token, string country);

    /// <summary>Builds the body the company sends for a notification, unsigned.</summary>
    /// <param name="notification">The notification, in neutral terms.</param>
    /// <returns>The raw body, as the company sends it.</returns>
    string NotificationBody(StubNotification notification);
}
