using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ArturRios.Billing.Testing.Tests.Fakes;

/// <summary>
/// The conforming fixture: it registers <see cref="FakeBillingProvider"/> from an API key, a webhook secret, a plan
/// map and a coupon map read under the kit prefix, the first two required. Rule-breaking fixtures derive from it and
/// change exactly one behavior.
/// </summary>
public class FakeFixture : IBillingProviderFixture
{
    public FakeFixture() => FakeStub = new FakeStub(() => StubCurrencies);

    public FakeStub FakeStub { get; }

    public string WebhookSecret { get; } = $"whsec_{Guid.NewGuid():N}";

    public IBillingProviderStub Stub => FakeStub;

    public virtual IWebhookSigner Signer => new FakeSigner(WebhookSecret);

    public virtual IWebhookSigner SignerWithAnotherSecret => new FakeSigner($"{WebhookSecret}_another");

    public virtual ProviderCapabilities Capabilities => new()
    {
        Styles = new HashSet<CheckoutStyles> { CheckoutStyles.Hosted },
        CanCancelCheckout = true,
        SubscriptionStatuses =
        [
            new("trialing", SubscriptionStates.Trialing),
            new("active", SubscriptionStates.Active),
            new("past_due", SubscriptionStates.PastDue),
            new("canceled", SubscriptionStates.Canceled)
        ],
        CheckoutStatuses =
        [
            new("open", CheckoutStates.Open),
            new("complete", CheckoutStates.Paid),
            new("expired", CheckoutStates.Expired)
        ],
        WebhookTolerance = TimeSpan.FromMinutes(5),
        Currencies = ["BRL"],
        TakesIdempotencyKeys = true
    };

    protected virtual string ProviderName => "fake";

    public virtual IReadOnlyDictionary<string, string> Settings(string prefix, ConformanceCatalog catalog) =>
        new Dictionary<string, string>
        {
            [$"{prefix}_API_KEY"] = $"sk_fake_{Guid.NewGuid():N}",
            [$"{prefix}_WEBHOOK_SECRET"] = WebhookSecret,
            [$"{prefix}_PLANS"] = $"{catalog.PlanCode}:{FakeStub.MonthlyPriceId}:{FakeStub.YearlyPriceId}," +
                                  $"{catalog.ProductCode}:{FakeStub.ProductPriceId}",
            [$"{prefix}_COUPONS"] = $"{catalog.CouponCode}:discount_fake"
        };

    public virtual IReadOnlyCollection<string> RequiredSettings(string prefix) =>
        [$"{prefix}_API_KEY", $"{prefix}_WEBHOOK_SECRET"];

    public virtual void Register(IServiceCollection services, Func<string, string?> read, string prefix,
        ReferenceProofOptions proofOptions)
    {
        var settings = ReadSettings(read, prefix);
        FakeStub.ProofOptions = StubProofOptions(proofOptions);
        services.AddSingleton<IBillingProvider>(provider => Provider(provider, settings, proofOptions));
    }

    /// <summary>
    /// The fake package's settings, read under the prefix it is given and nowhere else: an API key and a webhook
    /// secret it cannot start without, and a plan map and a coupon map it can. A missing or malformed one fails with
    /// the library's start-up failure, which names the setting in full and never a value (core BR-23 and BR-24).
    /// </summary>
    protected virtual FakeSettings ReadSettings(Func<string, string?> read, string prefix)
    {
        var settings = new PrefixedSettings(read, prefix);
        return new FakeSettings(settings.Required("API_KEY"), settings.Required("WEBHOOK_SECRET"),
            PlanMap.Parse(settings.Optional("PLANS"), settings.FullName("PLANS")),
            CouponMap.Parse(settings.Optional("COUPONS"), settings.FullName("COUPONS")));
    }

    /// <summary>The provider under test, built from its settings with the services it is resolved from.</summary>
    protected IBillingProvider Provider(IServiceProvider services, FakeSettings settings,
        ReferenceProofOptions proofOptions) => new FakeBillingProvider(ProviderName, FakeStub, settings.Plans,
        services.GetRequiredService<ILogger<FakeBillingProvider>>(), ApiClient(services), Breaks, settings.Coupons,
        SupportedStyles, settings.WebhookSecret, AcceptedTolerance, ProviderProofOptions(proofOptions));

    /// <summary>
    /// Registers the fake package's billing off, <see cref="FakeBillingOffProvider"/>, which keeps billing off's rule
    /// (core BR-25) unless <see cref="Breaks"/> names one it breaks: what the billing-off suite's own tests register
    /// in place of the library's <see cref="NullBillingProvider"/>. It reads no setting.
    /// </summary>
    public virtual void RegisterBillingOff(IServiceCollection services) =>
        services.AddSingleton<IBillingProvider>(provider => BillingOff(provider));

    /// <summary>The fake package's billing off, built with the services it is resolved from.</summary>
    protected IBillingProvider BillingOff(IServiceProvider services, HttpClient? api = null) =>
        new FakeBillingOffProvider(services.GetRequiredService<ILogger<FakeBillingOffProvider>>(), Breaks, api: api);

    /// <summary>
    /// The reference proof options the stub is told to go by: the ones the kit registers the provider with, for the
    /// conforming fixture.
    /// </summary>
    protected virtual ReferenceProofOptions StubProofOptions(ReferenceProofOptions registered) => registered;

    /// <summary>
    /// The reference proof options the registered provider signs and verifies with: the ones the kit registers it
    /// with, for the conforming fixture.
    /// </summary>
    protected virtual ReferenceProofOptions ProviderProofOptions(ReferenceProofOptions registered) => registered;

    /// <summary>How far from <c>now</c> the registered provider takes a signature: as declared, for the conforming fixture.</summary>
    protected virtual TimeSpan AcceptedTolerance => Capabilities.WebhookTolerance;

    /// <summary>The checkout styles the registered provider opens: the declared ones, for the conforming fixture.</summary>
    protected virtual IReadOnlyCollection<CheckoutStyles> SupportedStyles => [.. Capabilities.Styles];

    /// <summary>The currencies the stub's prices are sold in: the declared ones, for the conforming fixture.</summary>
    protected virtual IReadOnlyList<string> StubCurrencies => Capabilities.Currencies;

    protected virtual HttpClient? ApiClient(IServiceProvider provider) => null;

    /// <summary>The one rule the registered provider breaks; none for the conforming fixture.</summary>
    protected virtual ProviderBreaks Breaks => ProviderBreaks.Nothing;
}

/// <summary>The fake package's settings, as its registration reads them.</summary>
/// <param name="ApiKey">The key its API is called with.</param>
/// <param name="WebhookSecret">The secret its webhooks are verified, and its references proven, under.</param>
/// <param name="Plans">The plan map.</param>
/// <param name="Coupons">The coupon map.</param>
public sealed record FakeSettings(string ApiKey, string WebhookSecret, PlanMap Plans, CouponMap Coupons);
