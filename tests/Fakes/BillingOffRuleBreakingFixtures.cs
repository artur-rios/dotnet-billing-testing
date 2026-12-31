using Microsoft.Extensions.DependencyInjection;

namespace ArturRios.Billing.Testing.Tests.Fakes;

/// <summary>Its billing off answers every operation Ok with a value (UC-10 AF-01).</summary>
public sealed class BillingOffAnswersOkFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.BillingOffAnswersOk;
}

/// <summary>Its billing off answers every operation Rejected with a code of its own (UC-10 AF-01).</summary>
public sealed class BillingOffRejectsFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.BillingOffRejects;
}

/// <summary>Its billing off throws on every operation (UC-10 AF-01).</summary>
public sealed class BillingOffThrowsFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.BillingOffThrows;
}

/// <summary>Its billing off reads every webhook Unreadable (UC-10 AF-01).</summary>
public sealed class BillingOffReadsWebhooksUnreadableFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.BillingOffReadsWebhooksUnreadable;
}

/// <summary>Its billing off reads every webhook as an event it never verified (UC-10 AF-01).</summary>
public sealed class BillingOffReadsWebhooksAsEventsFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.BillingOffReadsWebhooksAsEvents;
}

/// <summary>Its billing off throws when it is given a webhook (UC-10 AF-01).</summary>
public sealed class BillingOffThrowsOnWebhooksFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.BillingOffThrowsOnWebhooks;
}

/// <summary>Its billing off answers no reading to a webhook (UC-10 AF-01).</summary>
public sealed class BillingOffAnswersNoReadingFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.BillingOffAnswersNoReading;
}

/// <summary>Its billing off registers no provider at all.</summary>
public sealed class RegistersNoBillingOffFixture : FakeFixture
{
    public override void RegisterBillingOff(IServiceCollection services)
    {
    }
}

/// <summary>Its billing off cannot be registered without a setting, which billing off has none of.</summary>
public sealed class BillingOffNeedsASettingFixture : FakeFixture
{
    public override void RegisterBillingOff(IServiceCollection services) =>
        throw new InvalidOperationException("The setting FAKE_MODE is required and is not set.");
}

/// <summary>
/// Its billing off asks its API for the prices before it answers, over an HTTP client: a request no stub answers
/// (kit BR-20).
/// </summary>
public sealed class BillingOffCallsItsApiFixture : FakeFixture
{
    public override void RegisterBillingOff(IServiceCollection services)
    {
        services.AddHttpClient("fake-api");
        services.AddSingleton<IBillingProvider>(provider =>
            BillingOff(provider, provider.GetRequiredService<IHttpClientFactory>().CreateClient("fake-api")));
    }
}
