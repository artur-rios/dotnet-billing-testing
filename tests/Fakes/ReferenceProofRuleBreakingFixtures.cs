namespace ArturRios.Billing.Testing.Tests.Fakes;

/// <summary>A provider whose settings map the catalog plan and not the catalog product (kit FR-PL-08).</summary>
public sealed class MapsNoProductFixture : FakeFixture
{
    public override IReadOnlyDictionary<string, string> Settings(string prefix, ConformanceCatalog catalog) =>
        new Dictionary<string, string>(base.Settings(prefix, catalog))
        {
            [$"{prefix}_PLANS"] = $"{catalog.PlanCode}:{FakeStub.MonthlyPriceId}:{FakeStub.YearlyPriceId}"
        };
}

/// <summary>Its provider opens a checkout that carries neither its reference nor a proof (FR-RF-01).</summary>
public sealed class SendsNoReferenceFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.SendsNoReference;
}

/// <summary>Its provider opens a checkout that carries its reference with no proof (FR-RF-01).</summary>
public sealed class SendsTheReferenceWithoutAProofFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.SendsTheReferenceWithoutAProof;
}

/// <summary>Its provider opens a checkout that carries another reference than the request's (FR-RF-01).</summary>
public sealed class SendsAnotherReferenceFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.SendsAnotherReference;
}

/// <summary>Its provider makes a checkout's proof under another secret than its webhook secret (FR-RF-01).</summary>
public sealed class ProvesReferencesUnderAnotherSecretFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ProvesReferencesUnderAnotherSecret;
}

/// <summary>Its provider proves the reference of no one-off purchase checkout (FR-RF-01).</summary>
public sealed class ProvesNoPurchaseCheckoutFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ProvesNoPurchaseCheckout;
}

/// <summary>Declared to open both styles, its provider proves the reference of no embedded checkout (FR-RF-01).</summary>
public sealed class ProvesNoEmbeddedCheckoutFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => base.Capabilities with
    {
        Styles = new HashSet<CheckoutStyles> { CheckoutStyles.Embedded, CheckoutStyles.Hosted }
    };

    protected override ProviderBreaks Breaks => ProviderBreaks.ProvesNoEmbeddedCheckout;
}

/// <summary>
/// Declared to open hosted checkouts only, its provider proves the reference of no embedded one, which the kit never
/// opens: no break.
/// </summary>
public sealed class ProvesNoEmbeddedCheckoutItNeverOpensFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ProvesNoEmbeddedCheckout;
}

/// <summary>Its provider reports no reference, whatever proof an event carries (FR-RF-02).</summary>
public sealed class ReportsNoReferenceFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ReportsNoReference;
}

/// <summary>Its provider reports the reference of no one-off purchase (FR-RF-02).</summary>
public sealed class ReportsNoPurchaseReferenceFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ReportsNoPurchaseReference;
}

/// <summary>Its provider reports a proven reference in upper case (FR-RF-02).</summary>
public sealed class NormalizesReferencesFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.NormalizesReferences;
}

/// <summary>
/// Its provider reports a word of its own as the reference of an event whose proof is missing or does not verify
/// (UC-07 AF-01 to AF-03).
/// </summary>
public sealed class ReportsAPlaceholderForAnUnprovenReferenceFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ReportsAPlaceholderForAnUnprovenReference;
}

/// <summary>Its provider reports a reference that comes with no proof (UC-07 AF-01).</summary>
public sealed class ReportsUnprovenReferencesFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ReportsUnprovenReferences;
}

/// <summary>Its provider takes an empty proof (UC-07 AF-02).</summary>
public sealed class TakesAnEmptyProofFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.TakesAnEmptyProof;
}

/// <summary>Its provider takes the start of the valid proof (UC-07 AF-02).</summary>
public sealed class TakesAProofCutShortFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.TakesAProofCutShort;
}

/// <summary>Its provider takes the valid proof with something after it (UC-07 AF-02).</summary>
public sealed class IgnoresWhatFollowsAProofFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.IgnoresWhatFollowsAProof;
}

/// <summary>Its provider takes any proof as long as the valid one (UC-07 AF-02, AF-03).</summary>
public sealed class TakesAnyProofOfTheRightLengthFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.TakesAnyProofOfTheRightLength;
}

/// <summary>Its provider takes the valid proof in upper case (UC-07 AF-02).</summary>
public sealed class ComparesProofsIgnoringCaseFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ComparesProofsIgnoringCase;
}

/// <summary>Its provider throws on a proof that is not hexadecimal (UC-07 AF-02, core BR-01).</summary>
public sealed class ThrowsOnAProofItCannotDecodeFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ThrowsOnAProofItCannotDecode;
}

/// <summary>
/// Its provider takes any proof written as one is, of another reference or made under another secret (UC-07 AF-03).
/// </summary>
public sealed class TakesAnyWellFormedProofFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.TakesAnyWellFormedProof;
}

/// <summary>
/// Its provider ignores the reference proof options it is registered with: it signs and verifies with the library's
/// default label, under the default field names (UC-07 AF-04).
/// </summary>
public sealed class IgnoresTheProofOptionsFixture : FakeFixture
{
    protected override ReferenceProofOptions ProviderProofOptions(ReferenceProofOptions registered) =>
        ReferenceProofOptions.Default;
}

/// <summary>
/// Its provider goes by the field names it is registered with, and signs and verifies with the library's default label
/// (UC-07 AF-04).
/// </summary>
public sealed class IgnoresTheProofLabelFixture : FakeFixture
{
    protected override ReferenceProofOptions ProviderProofOptions(ReferenceProofOptions registered) =>
        registered with { Label = ReferenceProofOptions.DefaultLabel };
}

/// <summary>
/// Its provider signs and verifies with the label it is registered with, under the library's default field names
/// (UC-07 AF-04).
/// </summary>
public sealed class IgnoresTheProofFieldNamesFixture : FakeFixture
{
    protected override ReferenceProofOptions ProviderProofOptions(ReferenceProofOptions registered) =>
        new() { Label = registered.Label };
}

/// <summary>
/// Its provider makes a checkout's proof with the library's default options, and verifies an event's as it was
/// registered (UC-07 AF-04).
/// </summary>
public sealed class SignsWithTheDefaultProofOptionsFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.SignsWithTheDefaultProofOptions;
}

/// <summary>
/// Its provider verifies an event's proof with the library's default options, and makes a checkout's as it was
/// registered (UC-07 AF-04).
/// </summary>
public sealed class VerifiesWithTheDefaultProofOptionsFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.VerifiesWithTheDefaultProofOptions;
}

/// <summary>
/// Its provider takes a proof made under the library's default label as well as one under the label it was registered
/// with (UC-07 AF-04).
/// </summary>
public sealed class TakesProofsUnderTheDefaultLabelTooFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.TakesProofsUnderTheDefaultLabelToo;
}

/// <summary>
/// Its provider keeps the contract, and the fixture does not tell its stub the reference proof options it is
/// registered with: the stub reads and writes the default field names, whatever the provider goes by (FR-RF-06).
/// </summary>
public sealed class DoesNotTellItsStubTheProofOptionsFixture : FakeFixture
{
    protected override ReferenceProofOptions StubProofOptions(ReferenceProofOptions registered) =>
        ReferenceProofOptions.Default;
}
