using Microsoft.Extensions.DependencyInjection;

namespace ArturRios.Billing.Testing;

/// <summary>
/// What a provider supplies to be checked: how to register its provider under test, the settings that map the
/// conformance catalog to its ids, its webhook secret, its stub, its signer and its capability declaration. The kit
/// creates a fresh fixture, with its parameterless constructor, for every check, and for every registration the
/// settings suite makes besides a check's own.
/// </summary>
/// <remarks>
/// A provider that runs under more than one configuration writes one fixture per configuration, and derives each suite
/// once per fixture.
/// </remarks>
public interface IBillingProviderFixture
{
    /// <summary>The webhook secret the settings carry, which <see cref="Signer"/> signs with.</summary>
    /// <remarks>
    /// A sentinel made for the fixture, never a real secret, of eight characters or more: every check fails when a
    /// log line of the provider under test carries it (the kit's BR-16).
    /// </remarks>
    string WebhookSecret { get; }

    /// <summary>The provider's stub, which every request of the provider under test must reach.</summary>
    IBillingProviderStub Stub { get; }

    /// <summary>Signs webhook bodies the way the provider does.</summary>
    IWebhookSigner Signer { get; }

    /// <summary>
    /// Signs webhook bodies the way <see cref="Signer"/> does, with a secret of the provider's form that is not
    /// <see cref="WebhookSecret"/>.
    /// </summary>
    /// <remarks>
    /// The kit cannot make a secret in a provider's form, so the fixture gives the signer: the provider under test,
    /// registered with <see cref="WebhookSecret"/>, must read a webhook this one signed as Invalid (core BR-08). It
    /// writes the same headers as <see cref="Signer"/>, with another signature.
    /// </remarks>
    IWebhookSigner SignerWithAnotherSecret { get; }

    /// <summary>The provider's capability declaration, which the kit validates before every check.</summary>
    ProviderCapabilities Capabilities { get; }

    /// <summary>
    /// Registers the provider under test, as an <see cref="IBillingProvider"/>, reading its settings under
    /// <paramref name="prefix"/> and routing every request it makes to <see cref="Stub"/>.
    /// </summary>
    /// <remarks>
    /// The settings suite also calls it, on fixtures made for it, with a <paramref name="read"/> that leaves a setting
    /// out, gives it another value, or knows the settings only by their names without the prefix: whatever the
    /// package's registration throws then must come through, since that failure is what the suite reads.
    /// </remarks>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="read">Reads a setting by its full name; null when it is not set.</param>
    /// <param name="prefix">The kit prefix to read the settings under.</param>
    /// <param name="proofOptions">
    /// The reference proof options the provider must use: <see cref="ReferenceProofOptions.Default"/>, or, in the
    /// reference proof suite, options with a label and field names of the kit's own. The fixture's
    /// <see cref="Stub"/> goes by their field names too, so the fixture tells it: it reads a checkout's reference
    /// and proof under them (<see cref="StubCall.Reference"/>, <see cref="StubCall.Proof"/>), and writes an event's
    /// under them (<see cref="StubSubscriptionEvent.Reference"/>, <see cref="StubPurchaseEvent.Reference"/> and
    /// their proofs).
    /// </param>
    void Register(IServiceCollection services, Func<string, string?> read, string prefix,
        ReferenceProofOptions proofOptions);

    /// <summary>
    /// The settings the provider needs under <paramref name="prefix"/>, mapping every code of
    /// <paramref name="catalog"/> to the provider's ids, with sentinel keys and secrets, never real ones.
    /// </summary>
    /// <remarks>
    /// Every check fails when a log line of the provider under test carries the value of a setting whose name says it
    /// holds a key, a secret, a token or a password (<c>API_KEY</c>, <c>WEBHOOK_SECRET</c>, <c>ACCESS_TOKEN</c>): make
    /// each a value of eight characters or more that no line would carry by chance (the kit's BR-16).
    /// </remarks>
    /// <param name="prefix">The kit prefix to put the settings under.</param>
    /// <param name="catalog">The catalog whose codes the settings map.</param>
    /// <returns>The settings, by full name.</returns>
    IReadOnlyDictionary<string, string> Settings(string prefix, ConformanceCatalog catalog);

    /// <summary>
    /// The full names, under <paramref name="prefix"/>, of the settings among <see cref="Settings"/> that the provider
    /// cannot be registered without: at least one.
    /// </summary>
    /// <remarks>
    /// The kit cannot tell a setting the provider requires from one it does without or has a default for (a coupon
    /// map, an address to return to), so the fixture names the required ones. The settings suite registers the
    /// provider once for each, from every setting but that one, and the registration must fail, naming the setting
    /// in full and showing no setting's value (core BR-24). A fixture that names none, or names a setting its
    /// <see cref="Settings"/> do not hold, fails that check.
    /// </remarks>
    /// <param name="prefix">The kit prefix the settings are under.</param>
    /// <returns>The names, each a key of <see cref="Settings"/> for the same prefix.</returns>
    IReadOnlyCollection<string> RequiredSettings(string prefix);
}
