using Xunit;

namespace ArturRios.Billing.Testing;

/// <summary>
/// What one check runs with: the provider under test, built afresh through a fresh fixture, and the stub, clock, log
/// capture and settings of this check alone.
/// </summary>
public sealed class CheckContext
{
    internal CheckContext(IBillingProviderFixture fixture, IBillingProvider provider, FixedClock clock, LogCapture logs,
        string prefix, IReadOnlyDictionary<string, string> settings, IServiceProvider services)
    {
        Fixture = fixture;
        Provider = provider;
        Clock = clock;
        Logs = logs;
        Prefix = prefix;
        Settings = settings;
        Services = services;
    }

    /// <summary>The check's fixture.</summary>
    public IBillingProviderFixture Fixture { get; }

    /// <summary>The provider under test, as the fixture registered it.</summary>
    public IBillingProvider Provider { get; }

    /// <summary>The fixture's stub.</summary>
    public IBillingProviderStub Stub => Fixture.Stub;

    /// <summary>The fixture's webhook signer.</summary>
    public IWebhookSigner Signer => Fixture.Signer;

    /// <summary>The fixture's capability declaration, already validated.</summary>
    public ProviderCapabilities Capabilities => Fixture.Capabilities;

    /// <summary>The conformance catalog the settings map.</summary>
    public ConformanceCatalog Catalog => ConformanceCatalog.Default;

    /// <summary>The check's clock, also registered as the provider's <see cref="TimeProvider"/>.</summary>
    public FixedClock Clock { get; }

    /// <summary>Every log line the provider under test wrote during the check.</summary>
    public LogCapture Logs { get; }

    /// <summary>The kit prefix the provider's settings are under.</summary>
    public string Prefix { get; }

    /// <summary>The settings the provider was registered from, by full name.</summary>
    public IReadOnlyDictionary<string, string> Settings { get; }

    /// <summary>The services the provider under test was resolved from.</summary>
    public IServiceProvider Services { get; }

    /// <summary>The running test's cancellation token, to pass to every call.</summary>
    public CancellationToken CancellationToken => TestContext.Current.CancellationToken;
}
