using ArturRios.Billing.Testing.Tests.Fakes;
using Xunit.Sdk;

namespace ArturRios.Billing.Testing.Tests.Suites;

/// <summary>The reference proof suite over any fixture; internal, so xUnit does not discover it.</summary>
internal sealed class ReferenceProofConformanceOver<TFixture> : ReferenceProofConformance<TFixture>
    where TFixture : IBillingProviderFixture, new();

/// <summary>A provider test project's derivation: the fake provider passes every reference proof check.</summary>
public sealed class FakeReferenceProofConformance : ReferenceProofConformance<FakeFixture>;

[Trait("Category", "Unit")]
public class ReferenceProofConformanceTests
{
    private const string Checkout = "ACheckoutSendsItsReferenceWithAProofThatVerifies";
    private const string ValidProof = "AnEventWithAValidProofReportsItsReference";
    private const string NoProof = "AnEventWithoutAProofReportsNoReference";
    private const string MalformedProof = "AnEventWithAMalformedProofReportsNoReference";
    private const string AnotherReference = "AnEventWithAProofOfAnotherReferenceReportsNoReference";
    private const string AnotherSecret = "AnEventWithAProofMadeUnderAnotherSecretReportsNoReference";
    private const string SignsAsRegistered = "AProviderRegisteredWithOtherProofOptionsSignsWithThem";
    private const string VerifiesAsRegistered = "AProviderRegisteredWithOtherProofOptionsVerifiesWithThem";

    private const string Sent = "CreateCheckout to send the reference of ";
    private const string Proven = " with a proof that ReferenceProof verifies under the fixture's webhook secret";
    private const string AsRegistered = " and the label of the reference proof options the provider was registered with, each in the field those options name ('kit_ref' and 'kit_ref_proof')";
    private const string RegisteredProof = "a reference and its valid proof, in the fields and under the label of the reference proof options the provider was registered with ('kit_ref' and 'kit_ref_proof')";
    private const string DefaultLabelProof = "a reference and a proof of it made under the library's default label, not the label the provider was registered with";

    [Fact]
    public async Task GivenAProviderThatIgnoresTheProofOptions_WhenTheReferenceProofSuiteRuns_ThenTheCheckFailsNamingCoreBr07()
    {
        // Given: the reference proof suite, derived over a fixture whose provider signs with the library's defaults
        var suite = new ReferenceProofConformanceOver<IgnoresTheProofOptionsFixture>();

        // When: the check of a checkout under other proof options runs
        var failure = await Record.ExceptionAsync(suite.AProviderRegisteredWithOtherProofOptionsSignsWithThem);

        // Then: it fails, and says which rule was broken and by which operation
        Assert.IsType<FailException>(failure);
        Assert.Contains("Core BR-07", failure.Message);
        Assert.Contains("CreateCheckout", failure.Message);
    }

    public static TheoryData<string, string, Func<Task>> RuleBreakingProviders => new()
    {
        // FR-RF-01: a checkout that does not carry its reference with a proof that verifies
        { "Core BR-05", $"{Sent}a subscription checkout in the Hosted style{Proven}, but the stub saw no reference", () => Over<SendsNoReferenceFixture>().ACheckoutSendsItsReferenceWithAProofThatVerifies() },
        { "Core BR-05", $"{Sent}a subscription checkout in the Hosted style{Proven}, but the stub saw the reference with no proof", () => Over<SendsTheReferenceWithoutAProofFixture>().ACheckoutSendsItsReferenceWithAProofThatVerifies() },
        { "Core BR-05", $"{Sent}a subscription checkout in the Hosted style{Proven}, but the stub saw another reference", () => Over<SendsAnotherReferenceFixture>().ACheckoutSendsItsReferenceWithAProofThatVerifies() },
        { "Core BR-05", $"{Sent}a subscription checkout in the Hosted style{Proven}, but the stub saw the reference with a proof that does not verify", () => Over<ProvesReferencesUnderAnotherSecretFixture>().ACheckoutSendsItsReferenceWithAProofThatVerifies() },
        { "Core BR-05", $"{Sent}a purchase checkout in the Hosted style{Proven}, but the stub saw the reference with no proof", () => Over<ProvesNoPurchaseCheckoutFixture>().ACheckoutSendsItsReferenceWithAProofThatVerifies() },
        { "Core BR-05", $"{Sent}a subscription checkout in the Embedded style{Proven}, but the stub saw the reference with no proof", () => Over<ProvesNoEmbeddedCheckoutFixture>().ACheckoutSendsItsReferenceWithAProofThatVerifies() },
        { "Core BR-05", $"{Sent}a subscription checkout in the Embedded style{Proven}, but the stub received no CreateCheckout call, the provider having answered Rejected with billing.style_not_supported", () => Over<DeclaresAStyleItDoesNotOpenFixture>().ACheckoutSendsItsReferenceWithAProofThatVerifies() },
        { "Kit FR-PL-08", "the fixture's settings to map the catalog code 'kit-product', but the provider refused it with billing.unknown_product", () => Over<MapsNoProductFixture>().ACheckoutSendsItsReferenceWithAProofThatVerifies() },
        { "Kit FR-PL-08", "the fixture's settings to map the catalog code 'kit-plan', but the provider refused it with billing.unknown_plan", () => Over<UnmappedPlanFixture>().ACheckoutSendsItsReferenceWithAProofThatVerifies() },

        // FR-RF-02: an event with a valid proof that does not report its reference, or is not read
        { "Core BR-06", "ReadWebhook to report the reference of a subscription event carrying a reference and its valid proof, but it reported no reference", () => Over<ReportsNoReferenceFixture>().AnEventWithAValidProofReportsItsReference() },
        { "Core BR-06", "ReadWebhook to report the reference of a purchase event carrying a reference and its valid proof, but it reported no reference", () => Over<ReportsNoPurchaseReferenceFixture>().AnEventWithAValidProofReportsItsReference() },
        { "Core BR-06", "ReadWebhook to report the reference of a subscription event carrying a reference and its valid proof, but it reported another reference", () => Over<NormalizesReferencesFixture>().AnEventWithAValidProofReportsItsReference() },
        { "Core BR-06", "ReadWebhook to read the subscription of a subscription event carrying a reference and its valid proof, but it read Invalid", () => Over<SignsWithAnotherSecretFixture>().AnEventWithAValidProofReportsItsReference() },
        { "Core BR-06", "ReadWebhook to read the subscription of a subscription event carrying a reference and its valid proof, but it read an event about no subscription", () => Over<DropsTheSubscriptionOfAnEventFixture>().AnEventWithAValidProofReportsItsReference() },
        { "Core BR-06", "ReadWebhook to read the purchase of a purchase event carrying a reference and its valid proof, but it read Unreadable", () => Over<ReadsNoPurchaseEventFixture>().AnEventWithAValidProofReportsItsReference() },

        // AF-01: a reference without a proof
        { "Core BR-06", "ReadWebhook to report no reference for a subscription event carrying a reference and no proof, but it reported the reference", () => Over<ReportsUnprovenReferencesFixture>().AnEventWithoutAProofReportsNoReference() },
        { "Core BR-06", "ReadWebhook to report no reference for a subscription event carrying a reference and no proof, but it reported another reference", () => Over<ReportsAPlaceholderForAnUnprovenReferenceFixture>().AnEventWithoutAProofReportsNoReference() },
        { "Core BR-06", "ReadWebhook to read the subscription of a subscription event carrying a reference and no proof, but it read Invalid", () => Over<SignsWithAnotherSecretFixture>().AnEventWithoutAProofReportsNoReference() },

        // AF-02: a malformed proof
        { "Core BR-06", "ReadWebhook to report no reference for a subscription event carrying a reference and an empty proof, but it reported the reference", () => Over<TakesAnEmptyProofFixture>().AnEventWithAMalformedProofReportsNoReference() },
        { "Core BR-06", "ReadWebhook to report no reference for a subscription event carrying a reference and its valid proof cut one character short, but it reported the reference", () => Over<TakesAProofCutShortFixture>().AnEventWithAMalformedProofReportsNoReference() },
        { "Core BR-06", "ReadWebhook to report no reference for a subscription event carrying a reference and its valid proof with one character more, but it reported the reference", () => Over<IgnoresWhatFollowsAProofFixture>().AnEventWithAMalformedProofReportsNoReference() },
        { "Core BR-06", "ReadWebhook to report no reference for a subscription event carrying a reference and a proof of the right length that is not hexadecimal, but it reported the reference", () => Over<TakesAnyProofOfTheRightLengthFixture>().AnEventWithAMalformedProofReportsNoReference() },
        { "Core BR-06", "ReadWebhook to report no reference for a subscription event carrying a reference and its valid proof in upper case, but it reported the reference", () => Over<ComparesProofsIgnoringCaseFixture>().AnEventWithAMalformedProofReportsNoReference() },
        { "Core BR-01", "ReadWebhook to answer a reading for a subscription event carrying a reference and its valid proof cut one character short, but it threw FormatException", () => Over<ThrowsOnAProofItCannotDecodeFixture>().AnEventWithAMalformedProofReportsNoReference() },
        { "Core BR-06", "ReadWebhook to read the subscription of a subscription event carrying a reference and an empty proof, but it read an event about no subscription", () => Over<DropsTheSubscriptionOfAnEventFixture>().AnEventWithAMalformedProofReportsNoReference() },

        // AF-03: a proof of another reference, or one made under another secret
        { "Core BR-06", "ReadWebhook to report no reference for a subscription event carrying a reference and the valid proof of another reference, but it reported the reference", () => Over<TakesAnyWellFormedProofFixture>().AnEventWithAProofOfAnotherReferenceReportsNoReference() },
        { "Core BR-06", "ReadWebhook to report no reference for a subscription event carrying a reference and a proof of it made under another secret than the fixture's webhook secret, but it reported the reference", () => Over<TakesAnyWellFormedProofFixture>().AnEventWithAProofMadeUnderAnotherSecretReportsNoReference() },
        { "Core BR-06", "ReadWebhook to report no reference for a subscription event carrying a reference and the valid proof of another reference, but it reported another reference", () => Over<ReportsAPlaceholderForAnUnprovenReferenceFixture>().AnEventWithAProofOfAnotherReferenceReportsNoReference() },
        { "Core BR-06", "ReadWebhook to read the purchase of a purchase event carrying a reference and the valid proof of another reference, but it read Unreadable", () => Over<ReadsNoPurchaseEventFixture>().AnEventWithAProofOfAnotherReferenceReportsNoReference() },
        { "Core BR-06", "ReadWebhook to read the purchase of a purchase event carrying a reference and a proof of it made under another secret than the fixture's webhook secret, but it read Unreadable", () => Over<ReadsNoPurchaseEventFixture>().AnEventWithAProofMadeUnderAnotherSecretReportsNoReference() },

        // AF-04: a provider that ignores the proof options it was registered with, when it opens a checkout
        { "Core BR-07", $"{Sent}a subscription checkout in the Hosted style{Proven}{AsRegistered}, but the stub saw no reference", () => Over<IgnoresTheProofOptionsFixture>().AProviderRegisteredWithOtherProofOptionsSignsWithThem() },
        { "Core BR-07", $"{Sent}a subscription checkout in the Hosted style{Proven}{AsRegistered}, but the stub saw no reference", () => Over<IgnoresTheProofFieldNamesFixture>().AProviderRegisteredWithOtherProofOptionsSignsWithThem() },
        { "Core BR-07", $"{Sent}a subscription checkout in the Hosted style{Proven}{AsRegistered}, but the stub saw the reference with a proof that does not verify", () => Over<IgnoresTheProofLabelFixture>().AProviderRegisteredWithOtherProofOptionsSignsWithThem() },
        { "Core BR-07", $"{Sent}a subscription checkout in the Hosted style{Proven}{AsRegistered}, but the stub saw no reference", () => Over<SignsWithTheDefaultProofOptionsFixture>().AProviderRegisteredWithOtherProofOptionsSignsWithThem() },
        { "Core BR-07", $"{Sent}a purchase checkout in the Hosted style{Proven}{AsRegistered}, but the stub saw the reference with no proof", () => Over<ProvesNoPurchaseCheckoutFixture>().AProviderRegisteredWithOtherProofOptionsSignsWithThem() },
        { "Core BR-07", $"{Sent}a subscription checkout in the Hosted style{Proven}{AsRegistered}, but the stub saw no reference", () => Over<DoesNotTellItsStubTheProofOptionsFixture>().AProviderRegisteredWithOtherProofOptionsSignsWithThem() },

        // AF-04: a provider that ignores the proof options it was registered with, when it reads an event
        { "Core BR-07", $"ReadWebhook to report the reference of a subscription event carrying {RegisteredProof}, but it reported no reference", () => Over<IgnoresTheProofOptionsFixture>().AProviderRegisteredWithOtherProofOptionsVerifiesWithThem() },
        { "Core BR-07", $"ReadWebhook to report the reference of a subscription event carrying {RegisteredProof}, but it reported no reference", () => Over<IgnoresTheProofFieldNamesFixture>().AProviderRegisteredWithOtherProofOptionsVerifiesWithThem() },
        { "Core BR-07", $"ReadWebhook to report the reference of a subscription event carrying {RegisteredProof}, but it reported no reference", () => Over<IgnoresTheProofLabelFixture>().AProviderRegisteredWithOtherProofOptionsVerifiesWithThem() },
        { "Core BR-07", $"ReadWebhook to report the reference of a subscription event carrying {RegisteredProof}, but it reported no reference", () => Over<VerifiesWithTheDefaultProofOptionsFixture>().AProviderRegisteredWithOtherProofOptionsVerifiesWithThem() },
        { "Core BR-07", $"ReadWebhook to report the reference of a purchase event carrying {RegisteredProof}, but it reported no reference", () => Over<ReportsNoPurchaseReferenceFixture>().AProviderRegisteredWithOtherProofOptionsVerifiesWithThem() },
        { "Core BR-07", $"ReadWebhook to report no reference for a subscription event carrying {DefaultLabelProof}, but it reported the reference", () => Over<TakesProofsUnderTheDefaultLabelTooFixture>().AProviderRegisteredWithOtherProofOptionsVerifiesWithThem() },
        { "Core BR-07", $"ReadWebhook to report no reference for a subscription event carrying {DefaultLabelProof}, but it reported the reference", () => Over<TakesAnyWellFormedProofFixture>().AProviderRegisteredWithOtherProofOptionsVerifiesWithThem() },
        { "Core BR-07", $"ReadWebhook to report the reference of a subscription event carrying {RegisteredProof}, but it reported no reference", () => Over<DoesNotTellItsStubTheProofOptionsFixture>().AProviderRegisteredWithOtherProofOptionsVerifiesWithThem() },
        { "Core BR-07", $"ReadWebhook to read the subscription of a subscription event carrying {RegisteredProof}, but it read Invalid", () => Over<SignsWithAnotherSecretFixture>().AProviderRegisteredWithOtherProofOptionsVerifiesWithThem() }
    };

    [Theory]
    [MemberData(nameof(RuleBreakingProviders))]
    public async Task GivenAProviderBreakingARule_WhenItsCheckRuns_ThenTheCheckFailsNamingTheRuleAndTheOperation(
        string rule, string fault, Func<Task> check)
    {
        // When
        var failure = await Record.ExceptionAsync(check);

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Contains(rule, failure.Message);
        Assert.Contains(fault, failure.Message);
    }

    private static readonly string[] EveryEventCheck =
        [ValidProof, NoProof, MalformedProof, AnotherReference, AnotherSecret, VerifiesAsRegistered];

    // Each wrong double, and the checks it must fail: every other check of the suite must pass against it.
    private static readonly Dictionary<Type, string[]> FailingChecks = new()
    {
        [typeof(SendsNoReferenceFixture)] = [Checkout, SignsAsRegistered],
        [typeof(SendsTheReferenceWithoutAProofFixture)] = [Checkout, SignsAsRegistered],
        [typeof(SendsAnotherReferenceFixture)] = [Checkout, SignsAsRegistered],
        [typeof(ProvesReferencesUnderAnotherSecretFixture)] = [Checkout, SignsAsRegistered],
        [typeof(ProvesNoPurchaseCheckoutFixture)] = [Checkout, SignsAsRegistered],
        [typeof(ProvesNoEmbeddedCheckoutFixture)] = [Checkout, SignsAsRegistered],
        // A checkout the provider refuses reaches no stub, and one for a code its settings do not map is the fixture's fault
        [typeof(DeclaresAStyleItDoesNotOpenFixture)] = [Checkout, SignsAsRegistered],
        [typeof(MapsNoProductFixture)] = [Checkout, SignsAsRegistered],
        [typeof(UnmappedPlanFixture)] = [Checkout, SignsAsRegistered],
        [typeof(ReportsNoReferenceFixture)] = [ValidProof, VerifiesAsRegistered],
        [typeof(ReportsNoPurchaseReferenceFixture)] = [ValidProof, VerifiesAsRegistered],
        [typeof(NormalizesReferencesFixture)] = [ValidProof, VerifiesAsRegistered],
        [typeof(ReportsAPlaceholderForAnUnprovenReferenceFixture)] =
            [NoProof, MalformedProof, AnotherReference, AnotherSecret, VerifiesAsRegistered],
        [typeof(ReportsUnprovenReferencesFixture)] = [NoProof],
        [typeof(TakesAnEmptyProofFixture)] = [MalformedProof],
        [typeof(TakesAProofCutShortFixture)] = [MalformedProof],
        [typeof(IgnoresWhatFollowsAProofFixture)] = [MalformedProof],
        [typeof(ComparesProofsIgnoringCaseFixture)] = [MalformedProof],
        [typeof(ThrowsOnAProofItCannotDecodeFixture)] = [MalformedProof],
        // A proof of the right length, or written as one is, is also what a proof of another reference, under another
        // secret or under another label is
        [typeof(TakesAnyProofOfTheRightLengthFixture)] =
            [MalformedProof, AnotherReference, AnotherSecret, VerifiesAsRegistered],
        [typeof(TakesAnyWellFormedProofFixture)] = [AnotherReference, AnotherSecret, VerifiesAsRegistered],
        [typeof(IgnoresTheProofOptionsFixture)] = [SignsAsRegistered, VerifiesAsRegistered],
        [typeof(IgnoresTheProofLabelFixture)] = [SignsAsRegistered, VerifiesAsRegistered],
        [typeof(IgnoresTheProofFieldNamesFixture)] = [SignsAsRegistered, VerifiesAsRegistered],
        [typeof(SignsWithTheDefaultProofOptionsFixture)] = [SignsAsRegistered],
        [typeof(VerifiesWithTheDefaultProofOptionsFixture)] = [VerifiesAsRegistered],
        [typeof(TakesProofsUnderTheDefaultLabelTooFixture)] = [VerifiesAsRegistered],
        // The provider keeps the contract: its stub reads and writes other fields than the provider's
        [typeof(DoesNotTellItsStubTheProofOptionsFixture)] = [SignsAsRegistered, VerifiesAsRegistered],
        // No event of the kit's is read as one about its subscription or its purchase, so none says anything of a reference
        [typeof(SignsWithAnotherSecretFixture)] = EveryEventCheck,
        [typeof(DropsTheSubscriptionOfAnEventFixture)] = EveryEventCheck,
        [typeof(ReadsNoPurchaseEventFixture)] = EveryEventCheck,
        // What a checkout answers, and what else it sends, are other suites' to check: the reference and its proof reached the stub
        [typeof(OkAsUnavailableFixture)] = [],
        [typeof(DropsTheCustomerEmailFixture)] = [],
        [typeof(ReadsEverySubscriptionAsActiveFixture)] = []
    };

    public static TheoryData<string, string> WrongDoubleChecks => Pairs(FailingChecks.Keys);

    [Theory]
    [MemberData(nameof(WrongDoubleChecks))]
    public async Task GivenAProviderBreakingOneRule_WhenEachCheckRuns_ThenOnlyTheChecksOfThatRuleFail(string fixture,
        string check)
    {
        // Given
        var fixtureType = FailingChecks.Keys.Single(type => type.Name == fixture);

        // When
        var failure = await RunAsync(fixtureType, check);

        // Then
        if (FailingChecks[fixtureType].Contains(check))
        {
            Assert.IsType<FailException>(failure);
        }
        else
        {
            Assert.True(failure is null, $"{check} failed over {fixture}: {failure?.Message}");
        }
    }

    private static readonly Type[] DeclaredVariants =
    [
        typeof(FakeFixture),
        typeof(SecondConfigurationFixture),
        typeof(HostedAndEmbeddedFixture),
        typeof(EmbeddedCheckoutFixture),
        typeof(EmbeddedWithAUrlFixture),
        typeof(DocumentsNoSubscriptionStatusFixture),
        typeof(DocumentsOnlyCanceledSubscriptionsFixture),
        typeof(SellsInTwoCurrenciesFixture),
        typeof(TakesNoKeysFixture),
        typeof(CannotCancelCheckoutFixture),
        typeof(ToleratesOneSecondFixture),
        typeof(SignsSeveralLowerCaseHeadersFixture),
        typeof(MapsAProductOutsideTheCatalogFixture),
        // A provider is held to the styles it declares: an embedded checkout it never opens proves nothing
        typeof(ProvesNoEmbeddedCheckoutItNeverOpensFixture)
    ];

    public static TheoryData<string, string> DeclaredVariantChecks => Pairs(DeclaredVariants);

    [Theory]
    [MemberData(nameof(DeclaredVariantChecks))]
    public async Task GivenAProviderKeepingTheContractAsItDeclares_WhenACheckRuns_ThenItPasses(string fixture,
        string check)
    {
        // Given
        var fixtureType = DeclaredVariants.Single(type => type.Name == fixture);

        // When
        var failure = await RunAsync(fixtureType, check);

        // Then
        Assert.True(failure is null, $"{check} failed over {fixture}: {failure?.Message}");
    }

    [Fact]
    public void GivenTheReferenceProofSuite_WhenItsChecksAreListed_ThenEveryRequirementHasItsChecks()
    {
        // When / Then: FR-RF-01; FR-RF-02; FR-RF-03; FR-RF-04; FR-RF-05, a check for each of its two proofs; and
        // FR-RF-06, a check for signing and one for verifying
        Assert.Equal(
        [
            "ACheckoutSendsItsReferenceWithAProofThatVerifies",
            "AProviderRegisteredWithOtherProofOptionsSignsWithThem",
            "AProviderRegisteredWithOtherProofOptionsVerifiesWithThem",
            "AnEventWithAMalformedProofReportsNoReference",
            "AnEventWithAProofMadeUnderAnotherSecretReportsNoReference",
            "AnEventWithAProofOfAnotherReferenceReportsNoReference",
            "AnEventWithAValidProofReportsItsReference",
            "AnEventWithoutAProofReportsNoReference"
        ], Checks);
    }

    [Fact]
    public async Task GivenACheckFailingOverAReference_WhenItFails_ThenTheFailureQuotesNeitherTheReferenceNorAProof()
    {
        // Given: every wrong double of the suite, each failing the checks of its rule
        var failures = new List<string>();
        foreach (var (fixture, checks) in FailingChecks)
        {
            foreach (var check in checks)
            {
                failures.Add((await RunAsync(fixture, check))!.Message);
            }
        }

        // When / Then: a reference the kit made starts with kit_reference_, and a proof is 64 hexadecimal characters
        Assert.NotEmpty(failures);
        Assert.All(failures, failure =>
        {
            Assert.DoesNotContain("kit_reference_", failure);
            Assert.DoesNotMatch("[0-9a-fA-F]{64}", failure);
        });
    }

    private static List<string> Checks => typeof(ReferenceProofConformance<FakeFixture>).GetMethods()
        .Where(method => method.GetCustomAttributes(typeof(FactAttribute), true).Length > 0)
        .Select(method => method.Name).Order(StringComparer.Ordinal).ToList();

    private static TheoryData<string, string> Pairs(IEnumerable<Type> fixtures)
    {
        var data = new TheoryData<string, string>();
        foreach (var fixture in fixtures)
        {
            foreach (var check in Checks)
            {
                data.Add(fixture.Name, check);
            }
        }

        return data;
    }

    private static async Task<Exception?> RunAsync(Type fixture, string check)
    {
        var suiteType = typeof(ReferenceProofConformanceOver<>).MakeGenericType(fixture);
        var suite = Activator.CreateInstance(suiteType)!;
        return await Record.ExceptionAsync(() => (Task)suiteType.GetMethod(check)!.Invoke(suite, null)!);
    }

    private static ReferenceProofConformanceOver<TFixture> Over<TFixture>()
        where TFixture : IBillingProviderFixture, new() => new();
}
