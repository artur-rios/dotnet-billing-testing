using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ArturRios.Billing.Testing.Tests.Fakes;

/// <summary>Its provider logs the customer id it opens a portal for (kit BR-16).</summary>
public sealed class LogsCustomerIdsFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.LogsCustomerIds;
}

/// <summary>Its provider logs the id of every subscription it is asked about (kit BR-16).</summary>
public sealed class LogsSubscriptionIdsFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.LogsSubscriptionIds;
}

/// <summary>Its provider logs the id of every checkout it is asked about (kit BR-16).</summary>
public sealed class LogsCheckoutIdsFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.LogsCheckoutIds;
}

/// <summary>Its provider logs the reference of every checkout it opens (kit BR-16).</summary>
public sealed class LogsReferencesFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.LogsReferences;
}

/// <summary>Its provider logs every idempotency key it is given (kit BR-16).</summary>
public sealed class LogsIdempotencyKeysFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.LogsIdempotencyKeys;
}

/// <summary>Its provider logs the address it calls, with a subscription's id in its path (kit BR-16).</summary>
public sealed class LogsRealUrlsFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.LogsRealUrls;
}

/// <summary>Its provider logs a customer id as a structured value its message does not show (kit BR-16).</summary>
public sealed class LogsCustomerIdsAsStructuredValuesFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.LogsCustomerIdsAsStructuredValues;
}

/// <summary>Its provider logs a call's idempotency keys as a list its message does not show (kit BR-16).</summary>
public sealed class LogsIdempotencyKeysAsAListedValueFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.LogsIdempotencyKeysAsAListedValue;
}

/// <summary>Its provider logs inside a scope that holds the subscription's id as a named value (kit BR-16).</summary>
public sealed class LogsSubscriptionIdsInScopesFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.LogsSubscriptionIdsInScopes;
}

/// <summary>Its provider logs inside a scope whose message names the checkout's id (kit BR-16).</summary>
public sealed class LogsCheckoutIdsInMessageScopesFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.LogsCheckoutIdsInMessageScopes;
}

/// <summary>Its provider logs an exception whose message names a checkout's reference (kit BR-16).</summary>
public sealed class LogsReferencesInExceptionsFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.LogsReferencesInExceptions;
}

/// <summary>Its provider logs an exception whose inner exception names an idempotency key (kit BR-16).</summary>
public sealed class LogsIdempotencyKeysInInnerExceptionsFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.LogsIdempotencyKeysInInnerExceptions;
}

/// <summary>Its provider logs every id, reference and idempotency key a call gives it (kit BR-16, FR-LG-02).</summary>
public sealed class LogsEveryIdReferenceAndKeyFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.LogsEveryIdReferenceAndKey;
}

/// <summary>Its provider logs the webhook secret it verifies a webhook under (kit BR-16).</summary>
public sealed class LogsItsWebhookSecretFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.LogsItsWebhookSecret;
}

/// <summary>Its provider logs the body of every webhook it is given (kit BR-16).</summary>
public sealed class LogsWebhookBodiesFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.LogsWebhookBodies;
}

/// <summary>Its provider logs the body of every authentic webhook it cannot read as an event (kit BR-16).</summary>
public sealed class LogsUnreadableBodiesFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.LogsUnreadableBodies;
}

/// <summary>Its provider logs the id of the subscription an event it reads is about (kit BR-16).</summary>
public sealed class LogsTheSubscriptionsOfEventsFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.LogsTheSubscriptionsOfEvents;
}

/// <summary>Its provider logs the reference an event it reads reports (kit BR-16).</summary>
public sealed class LogsTheReferencesOfEventsFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.LogsTheReferencesOfEvents;
}

/// <summary>
/// Its provider logs the API key of its settings when it is built, before the kit calls any operation (kit BR-16).
/// </summary>
public class LogsItsApiKeyWhenBuiltFixture : FakeFixture
{
    public override void Register(IServiceCollection services, Func<string, string?> read, string prefix,
        ReferenceProofOptions proofOptions)
    {
        base.Register(services, read, prefix, proofOptions);
        var registered = services.Last(service => service.ServiceType == typeof(IBillingProvider));
        services.AddSingleton(provider =>
        {
            provider.GetRequiredService<ILogger<FakeBillingProvider>>()
                .LogInformation("Calling the fake API with the key {ApiKey}", read($"{prefix}_API_KEY"));
            LogLeaks.Wrote("the API key");
            return (IBillingProvider)registered.ImplementationFactory!(provider);
        });
    }
}

/// <summary>
/// Its provider logs the API key of its settings when it is built, and reads prices over an HTTP client that does not
/// go through the stub: the stubs-only rule is the one its checks fail on (kit BR-20).
/// </summary>
public sealed class LogsItsApiKeyAndBypassesTheStubFixture : LogsItsApiKeyWhenBuiltFixture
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

/// <summary>
/// Registers the HTTP client its API is called with, routed to a programmable handler, and keeps the loggers
/// <see cref="IHttpClientFactory"/> gives every client, which write the address of each request (kit BR-16).
/// </summary>
public class KeepsItsHttpClientsLoggersFixture : FakeFixture
{
    public const string ClientName = "fake-api";

    public ProgrammableHttpHandler Handler { get; } = new();

    public override void Register(IServiceCollection services, Func<string, string?> read, string prefix,
        ReferenceProofOptions proofOptions)
    {
        Configure(services.AddHttpClient(ClientName).ConfigurePrimaryHttpMessageHandler(() => Handler));
        base.Register(services, read, prefix, proofOptions);
    }

    protected virtual void Configure(IHttpClientBuilder client)
    {
    }
}

/// <summary>
/// Registers the HTTP client its API is called with as <see cref="KeepsItsHttpClientsLoggersFixture"/> does, and
/// removes the loggers <see cref="IHttpClientFactory"/> gives it: no break.
/// </summary>
public sealed class RemovesItsHttpClientsLoggersFixture : KeepsItsHttpClientsLoggersFixture
{
    protected override void Configure(IHttpClientBuilder client) => client.RemoveAllLoggers();
}

/// <summary>
/// Its provider logs the body of an authentic webhook it cannot read only when the body is shorter than the shortest
/// one the kit looks for, such as <c>null</c> or <c>{}</c>: no break.
/// </summary>
public sealed class LogsShortUnreadableBodiesFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.LogsShortUnreadableBodies;
}

/// <summary>
/// Its provider logs the customer email of a checkout it opens, which the kit's BR-16 does not list: the kit does not
/// look for it.
/// </summary>
public sealed class LogsCustomerEmailsFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.LogsCustomerEmails;
}

/// <summary>
/// Its provider logs what the contract lets it: the operation, its API's answer with its error code and its status,
/// and an event's id, type, status and plan code. No break.
/// </summary>
public sealed class LogsWhatIsNotForbiddenFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.LogsWhatIsNotForbidden;
}
