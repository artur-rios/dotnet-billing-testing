using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ArturRios.Billing.Testing.Tests.Fakes;

/// <summary>
/// The conforming fixture: it registers <see cref="FakeBillingProvider"/> from an API key, a webhook secret, a plan
/// map and a coupon map read under the kit prefix. Rule-breaking fixtures derive from it and change exactly one
/// behavior.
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

    public virtual void Register(IServiceCollection services, Func<string, string?> read, string prefix,
        ReferenceProofOptions proofOptions)
    {
        var settings = new PrefixedSettings(read, prefix);
        settings.Required("API_KEY");
        var plans = PlanMap.Parse(settings.Optional("PLANS"), settings.FullName("PLANS"));
        var coupons = CouponMap.Parse(settings.Optional("COUPONS"), settings.FullName("COUPONS"));
        var webhookSecret = settings.Optional("WEBHOOK_SECRET");
        FakeStub.ProofOptions = StubProofOptions(proofOptions);
        services.AddSingleton<IBillingProvider>(provider => new FakeBillingProvider(ProviderName, FakeStub, plans,
            provider.GetRequiredService<ILogger<FakeBillingProvider>>(), ApiClient(provider), Breaks, coupons,
            SupportedStyles, webhookSecret, AcceptedTolerance, ProviderProofOptions(proofOptions)));
    }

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
