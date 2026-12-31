namespace ArturRios.Billing.Testing.Tests.Fakes;

/// <summary>A provider that declares, and takes, a webhook tolerance of ten minutes.</summary>
public sealed class ToleratesTenMinutesFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities =>
        base.Capabilities with { WebhookTolerance = TimeSpan.FromMinutes(10) };
}

/// <summary>A provider that declares, and takes, a webhook tolerance of one second, the least a signer can tell apart.</summary>
public sealed class ToleratesOneSecondFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities =>
        base.Capabilities with { WebhookTolerance = TimeSpan.FromSeconds(1) };
}

/// <summary>
/// A provider whose signer writes two headers, a delivery id beside the signature, with their names in lower case:
/// a webhook without its signature header still carries the other.
/// </summary>
public class SignsSeveralLowerCaseHeadersFixture : FakeFixture
{
    public override IWebhookSigner Signer => new SeveralLowerCaseHeadersSigner(new FakeSigner(WebhookSecret));

    public override IWebhookSigner SignerWithAnotherSecret =>
        new SeveralLowerCaseHeadersSigner(new FakeSigner($"{WebhookSecret}_another"));

    private sealed class SeveralLowerCaseHeadersSigner(FakeSigner signer) : IWebhookSigner
    {
        public string SignatureHeaderName => signer.SignatureHeaderName.ToLowerInvariant();

        public IReadOnlyDictionary<string, string> Sign(string body, DateTimeOffset at) => new Dictionary<string, string>
        {
            ["fake-delivery"] = "dlv_fake",
            [SignatureHeaderName] = signer.Sign(body, at)[signer.SignatureHeaderName]
        };
    }
}

/// <summary>
/// A provider whose signer with another secret writes its one header under a lower-case name: another header than its
/// signer's, and another signature.
/// </summary>
public sealed class SignsWithAnotherSecretInLowerCaseFixture : FakeFixture
{
    public override IWebhookSigner SignerWithAnotherSecret =>
        new LowerCaseSigner(new FakeSigner($"{WebhookSecret}_another"));

    private sealed class LowerCaseSigner(FakeSigner signer) : IWebhookSigner
    {
        public string SignatureHeaderName => signer.SignatureHeaderName.ToLowerInvariant();

        public IReadOnlyDictionary<string, string> Sign(string body, DateTimeOffset at) => new Dictionary<string, string>
        {
            [SignatureHeaderName] = signer.Sign(body, at)[signer.SignatureHeaderName]
        };
    }
}

/// <summary>Its signer writes no header at all, so nothing the kit sends is signed (FR-WH-03).</summary>
public sealed class SignsWithNoHeaderFixture : FakeFixture
{
    public override IWebhookSigner Signer => new HeaderlessSigner();

    private sealed class HeaderlessSigner : IWebhookSigner
    {
        public string SignatureHeaderName => FakeSigner.HeaderName;

        public IReadOnlyDictionary<string, string> Sign(string body, DateTimeOffset at) =>
            new Dictionary<string, string>();
    }
}

/// <summary>Its declaration says ten minutes of tolerance; its provider takes five (FR-WH-06).</summary>
public sealed class DeclaresATenMinuteToleranceFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities =>
        base.Capabilities with { WebhookTolerance = TimeSpan.FromMinutes(10) };

    protected override TimeSpan AcceptedTolerance => FakeBillingProvider.WebhookTolerance;
}

/// <summary>Its declaration says four minutes of tolerance; its provider takes five (UC-06 AF-03).</summary>
public sealed class DeclaresAFourMinuteToleranceFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities =>
        base.Capabilities with { WebhookTolerance = TimeSpan.FromMinutes(4) };

    protected override TimeSpan AcceptedTolerance => FakeBillingProvider.WebhookTolerance;
}

/// <summary>Its signer with another secret is its own signer: nothing it signs is signed with another secret (FR-WH-02).</summary>
public sealed class GivesItsOwnSignerAsAnotherSecretsFixture : FakeFixture
{
    public override IWebhookSigner SignerWithAnotherSecret => Signer;
}

/// <summary>Its signer names a signature header it does not write (FR-WH-03).</summary>
public sealed class NamesAHeaderItsSignerDoesNotWriteFixture : FakeFixture
{
    public override IWebhookSigner Signer => new MisnamedSigner(new FakeSigner(WebhookSecret));

    private sealed class MisnamedSigner(FakeSigner signer) : IWebhookSigner
    {
        public string SignatureHeaderName => "Fake-Signed";

        public IReadOnlyDictionary<string, string> Sign(string body, DateTimeOffset at) => signer.Sign(body, at);
    }
}

/// <summary>Its provider checks no signature against its secret (UC-06 AF-01).</summary>
public sealed class VerifiesNoSignatureFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.VerifiesNoSignature;
}

/// <summary>Its provider reads a webhook that carries no signature header (UC-06 AF-02).</summary>
public sealed class ReadsUnsignedWebhooksFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ReadsUnsignedWebhooks;
}

/// <summary>
/// Its provider reads a webhook that carries no signature header, and its signer writes another header beside the
/// signature (UC-06 AF-02).
/// </summary>
public sealed class ReadsUnsignedWebhooksWithSeveralHeadersFixture : SignsSeveralLowerCaseHeadersFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ReadsUnsignedWebhooks;
}

/// <summary>Its provider takes a signature however long before <c>now</c> it was made (UC-06 AF-03).</summary>
public sealed class TakesOldSignaturesFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.TakesOldSignatures;
}

/// <summary>Its provider takes a signature however long after <c>now</c> it was made (UC-06 AF-03).</summary>
public sealed class TakesSignaturesFromTheFutureFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.TakesSignaturesFromTheFuture;
}

/// <summary>Its provider refuses a signature made exactly its tolerance from <c>now</c> (FR-WH-06).</summary>
public sealed class RefusesASignatureAtTheToleranceFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.RefusesASignatureAtTheTolerance;
}

/// <summary>Its provider refuses every signature made after <c>now</c> (FR-WH-06).</summary>
public sealed class RefusesSignaturesFromTheFutureFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.RefusesSignaturesFromTheFuture;
}

/// <summary>Its provider checks a signature's time against a clock of its own (FR-WH-09).</summary>
public sealed class ReadsItsOwnClockFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ReadsItsOwnClock;
}

/// <summary>Its provider reads an event about a one-off purchase Unreadable (FR-WH-01).</summary>
public sealed class ReadsNoPurchaseEventFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ReadsNoPurchaseEvent;
}

/// <summary>Its provider finds its signature header only under the exact name its API writes (FR-WH-08).</summary>
public sealed class MatchesHeaderNamesExactlyFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.MatchesHeaderNamesExactly;
}

/// <summary>Its provider finds its signature header in lower and in upper case, and not in mixed case (FR-WH-08).</summary>
public sealed class MissesMixedCaseHeaderNamesFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.MissesMixedCaseHeaderNames;
}

/// <summary>Its provider reads another event when its signature header arrives under another case (FR-WH-08).</summary>
public sealed class DropsTheSubscriptionUnderRecasedHeadersFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.DropsTheSubscriptionUnderRecasedHeaders;
}

/// <summary>Its provider reads an authentic body it cannot parse Invalid (UC-06 AF-04).</summary>
public sealed class ReadsMalformedBodiesInvalidFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ReadsMalformedBodiesInvalid;
}

/// <summary>Its provider reads an authentic body it cannot parse as an event about nothing (UC-06 AF-04).</summary>
public sealed class ReadsMalformedBodiesAsEventsFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ReadsMalformedBodiesAsEvents;
}

/// <summary>Its provider answers no reading to an empty body (FR-WH-10).</summary>
public sealed class AnswersNoReadingToAnEmptyBodyFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.AnswersNoReadingToAnEmptyBody;
}

/// <summary>Its provider throws on an authentic body it cannot parse (UC-06 AF-05).</summary>
public sealed class ThrowsOnMalformedBodiesFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ThrowsOnMalformedBodies;
}

/// <summary>Its provider throws when a webhook carries no signature header (UC-06 AF-05).</summary>
public sealed class ThrowsOnAMissingSignatureHeaderFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ThrowsOnAMissingSignatureHeader;
}

/// <summary>Its provider throws when its signature header holds no signature (UC-06 AF-05).</summary>
public sealed class ThrowsOnAnUnreadableSignatureFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ThrowsOnAnUnreadableSignature;
}
