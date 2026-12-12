using ArturRios.Billing.Gateway;
using Xunit;

namespace ArturRios.Billing.Testing;

/// <summary>
/// What one gateway check runs with: the gateway under test, built afresh through a fresh fixture, and the stub, clock,
/// log capture and settings of this check alone.
/// </summary>
public sealed class GatewayCheckContext
{
    internal GatewayCheckContext(IPaymentGatewayFixture fixture, IPaymentGateway gateway, FixedClock clock,
        LogCapture logs, string prefix, IReadOnlyDictionary<string, string> settings, IServiceProvider services)
    {
        Fixture = fixture;
        Gateway = gateway;
        Clock = clock;
        Logs = logs;
        Prefix = prefix;
        Settings = settings;
        Services = services;
    }

    /// <summary>The check's fixture.</summary>
    public IPaymentGatewayFixture Fixture { get; }

    /// <summary>The gateway under test, as the fixture registered it.</summary>
    public IPaymentGateway Gateway { get; }

    /// <summary>The fixture's stub.</summary>
    public IPaymentGatewayStub Stub => Fixture.Stub;

    /// <summary>The fixture's notification signer.</summary>
    public IWebhookSigner Signer => Fixture.Signer;

    /// <summary>The fixture's capability declaration, already validated.</summary>
    public GatewayCapabilities Capabilities => Fixture.Capabilities;

    /// <summary>The check's clock, also registered as the gateway's <see cref="TimeProvider"/>.</summary>
    public FixedClock Clock { get; }

    /// <summary>Every log line the gateway under test wrote during the check.</summary>
    public LogCapture Logs { get; }

    /// <summary>The kit prefix the gateway's settings are under.</summary>
    public string Prefix { get; }

    /// <summary>The settings the gateway was registered from, by full name.</summary>
    public IReadOnlyDictionary<string, string> Settings { get; }

    /// <summary>The services the gateway under test was resolved from.</summary>
    public IServiceProvider Services { get; }

    /// <summary>The running test's cancellation token, to pass to every call.</summary>
    public CancellationToken CancellationToken => TestContext.Current.CancellationToken;
}
