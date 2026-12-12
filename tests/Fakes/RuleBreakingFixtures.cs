using System.Net;
using Microsoft.Extensions.DependencyInjection;

namespace ArturRios.Billing.Testing.Tests.Fakes;

/// <summary>A second configuration of the fake provider, as Stripe runs under two merchant models (AF-02).</summary>
public sealed class SecondConfigurationFixture : FakeFixture
{
    protected override string ProviderName => "fake-second";
}

/// <summary>Declares no checkout style (AF-01).</summary>
public sealed class NoStyleFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities =>
        base.Capabilities with { Styles = new HashSet<CheckoutStyles>() };
}

/// <summary>Lists a subscription status twice (AF-01).</summary>
public sealed class StatusTwiceFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => base.Capabilities with
    {
        SubscriptionStatuses = [new("active", SubscriptionStates.Active), new("active", SubscriptionStates.PastDue)]
    };
}

/// <summary>Declares a webhook tolerance of zero (AF-01).</summary>
public sealed class ZeroToleranceFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => base.Capabilities with { WebhookTolerance = TimeSpan.Zero };
}

/// <summary>Its settings do not map the catalog's plan (AF-03).</summary>
public sealed class UnmappedPlanFixture : FakeFixture
{
    public override IReadOnlyDictionary<string, string> Settings(string prefix, ConformanceCatalog catalog) =>
        base.Settings(prefix, catalog)
            .Where(setting => setting.Key != $"{prefix}_PLANS")
            .ToDictionary();
}

/// <summary>Its provider reads prices over an HTTP client that does not go through the stub (AF-04).</summary>
public sealed class BypassesTheStubFixture : FakeFixture
{
    public override void Register(IServiceCollection services, Func<string, string?> read, string prefix,
        ReferenceProofOptions proofOptions)
    {
        services.AddHttpClient("fake-api");
        base.Register(services, read, prefix, proofOptions);
    }

    protected override HttpClient ApiClient(IServiceProvider provider) =>
        provider.GetRequiredService<IHttpClientFactory>().CreateClient("fake-api");
}

/// <summary>Its provider reads prices over an HTTP client routed through a programmable handler: no bypass.</summary>
public sealed class HttpStubFixture : FakeFixture
{
    public ProgrammableHttpHandler Handler { get; } = new();

    public override void Register(IServiceCollection services, Func<string, string?> read, string prefix,
        ReferenceProofOptions proofOptions)
    {
        Handler.Answer(HttpMethod.Get, "/v1/prices", HttpStatusCode.OK, "[]");
        services.AddHttpClient("fake-api").ConfigurePrimaryHttpMessageHandler(() => Handler);
        base.Register(services, read, prefix, proofOptions);
    }

    protected override HttpClient ApiClient(IServiceProvider provider) =>
        provider.GetRequiredService<IHttpClientFactory>().CreateClient("fake-api");
}

/// <summary>Declares no capabilities at all.</summary>
public sealed class NoDeclarationFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => null!;
}

/// <summary>Gives no settings at all.</summary>
public sealed class NoSettingsFixture : FakeFixture
{
    public override IReadOnlyDictionary<string, string> Settings(string prefix, ConformanceCatalog catalog) => null!;
}

/// <summary>Registers no provider at all.</summary>
public sealed class RegistersNothingFixture : FakeFixture
{
    public override void Register(IServiceCollection services, Func<string, string?> read, string prefix,
        ReferenceProofOptions proofOptions)
    {
    }
}

/// <summary>Its settings lack the API key its registration requires, so registering throws.</summary>
public sealed class MissingKeyFixture : FakeFixture
{
    public override IReadOnlyDictionary<string, string> Settings(string prefix, ConformanceCatalog catalog) =>
        base.Settings(prefix, catalog)
            .Where(setting => setting.Key != $"{prefix}_API_KEY")
            .ToDictionary();
}
