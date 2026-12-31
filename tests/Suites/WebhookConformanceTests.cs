using ArturRios.Billing.Testing.Tests.Fakes;
using Xunit.Sdk;

namespace ArturRios.Billing.Testing.Tests.Suites;

/// <summary>The webhook suite over any fixture; internal, so xUnit does not discover it.</summary>
internal sealed class WebhookConformanceOver<TFixture> : WebhookConformance<TFixture>
    where TFixture : IBillingProviderFixture, new();

/// <summary>A provider test project's derivation: the fake provider passes every webhook check.</summary>
public sealed class FakeWebhookConformance : WebhookConformance<FakeFixture>;

[Trait("Category", "Unit")]
public class WebhookConformanceTests
{
    private const string SignedAtNow = "AWebhookSignedAtNowReadsAsAnEvent";
    private const string AnotherSecret = "AWebhookSignedWithAnotherSecretIsInvalid";
    private const string NoSignatureHeader = "AWebhookWithNoSignatureHeaderIsInvalid";
    private const string BeyondBefore = "AWebhookSignedASecondBeyondTheToleranceBeforeNowIsInvalid";
    private const string BeyondAfter = "AWebhookSignedASecondBeyondTheToleranceAfterNowIsInvalid";
    private const string AtTheTolerance = "AWebhookSignedExactlyAtTheToleranceReadsAsAnEvent";
    private const string Malformed = "AnAuthenticWebhookWithAMalformedPayloadIsUnreadable";
    private const string HeaderCase = "HeaderNamesMatchInAnyCase";
    private const string CallersTime = "AWebhookIsCheckedAgainstTheTimeTheCallerPasses";
    private const string NeverThrows = "ReadingAWebhookNeverThrows";

    [Fact]
    public async Task GivenAProviderThatThrowsOnAMalformedBody_WhenTheWebhookSuiteRuns_ThenTheCheckFailsNamingCoreBr01()
    {
        // Given: the webhook suite, derived over a fixture whose provider throws on a body it cannot parse
        var suite = new WebhookConformanceOver<ThrowsOnMalformedBodiesFixture>();

        // When: the check of a malformed payload runs
        var failure = await Record.ExceptionAsync(suite.AnAuthenticWebhookWithAMalformedPayloadIsUnreadable);

        // Then: it fails, and says which rule was broken and by which operation
        Assert.IsType<FailException>(failure);
        Assert.Contains("Core BR-01", failure.Message);
        Assert.Contains("ReadWebhook", failure.Message);
    }

    public static TheoryData<string, string, Func<Task>> RuleBreakingProviders => new()
    {
        // FR-WH-01: a webhook signed at now that does not read as an event
        { "Core BR-08", "ReadWebhook to read an event from a subscription event signed by the fixture's signer at now, but it read Invalid", () => Over<SignsWithAnotherSecretFixture>().AWebhookSignedAtNowReadsAsAnEvent() },
        { "Core BR-08", "ReadWebhook to read an event from a purchase event signed by the fixture's signer at now, but it read Unreadable", () => Over<ReadsNoPurchaseEventFixture>().AWebhookSignedAtNowReadsAsAnEvent() },

        // AF-01: a body signed with another secret
        { "Core BR-08", "ReadWebhook to read Invalid from a subscription event signed with another secret than the provider's, but it read a subscription in the state Active with the raw status 'active'", () => Over<VerifiesNoSignatureFixture>().AWebhookSignedWithAnotherSecretIsInvalid() },
        { "Kit FR-PL-04", "the fixture's SignerWithAnotherSecret to sign with a secret that is not its Signer's, but both wrote the same headers for the same body at the same time", () => Over<GivesItsOwnSignerAsAnotherSecretsFixture>().AWebhookSignedWithAnotherSecretIsInvalid() },

        // AF-02: no signature header
        { "Core BR-08", "ReadWebhook to read Invalid from a signed subscription event sent without its 'Fake-Signature' header, but it read a subscription in the state Active with the raw status 'active'", () => Over<ReadsUnsignedWebhooksFixture>().AWebhookWithNoSignatureHeaderIsInvalid() },
        { "Core BR-08", "ReadWebhook to read Invalid from a signed subscription event sent without its 'fake-signature' header, but it read a subscription in the state Active with the raw status 'active'", () => Over<ReadsUnsignedWebhooksWithSeveralHeadersFixture>().AWebhookWithNoSignatureHeaderIsInvalid() },
        { "Kit FR-PL-04", "the fixture's signer to write the header its SignatureHeaderName names, 'Fake-Signed', but it wrote Fake-Signature", () => Over<NamesAHeaderItsSignerDoesNotWriteFixture>().AWebhookWithNoSignatureHeaderIsInvalid() },
        { "Kit FR-PL-04", "the fixture's signer to write the header its SignatureHeaderName names, 'Fake-Signature', but it wrote no header", () => Over<SignsWithNoHeaderFixture>().AWebhookWithNoSignatureHeaderIsInvalid() },

        // AF-03: a body signed one second beyond the tolerance, before or after now
        { "Core BR-08", "ReadWebhook to read Invalid from a subscription event signed one second more than the declared tolerance of 00:05:00 before now, but it read a subscription in the state Active with the raw status 'active'", () => Over<TakesOldSignaturesFixture>().AWebhookSignedASecondBeyondTheToleranceBeforeNowIsInvalid() },
        { "Core BR-08", "ReadWebhook to read Invalid from a subscription event signed one second more than the declared tolerance of 00:05:00 after now, but it read a subscription in the state Active with the raw status 'active'", () => Over<TakesSignaturesFromTheFutureFixture>().AWebhookSignedASecondBeyondTheToleranceAfterNowIsInvalid() },
        { "Core BR-08", "signed one second more than the declared tolerance of 00:04:00 before now, but it read a subscription", () => Over<DeclaresAFourMinuteToleranceFixture>().AWebhookSignedASecondBeyondTheToleranceBeforeNowIsInvalid() },
        { "Core BR-08", "signed one second more than the declared tolerance of 00:04:00 after now, but it read a subscription", () => Over<DeclaresAFourMinuteToleranceFixture>().AWebhookSignedASecondBeyondTheToleranceAfterNowIsInvalid() },

        // FR-WH-06: a body signed exactly the tolerance from now that does not read as an event
        { "Core BR-08", "ReadWebhook to read an event from a subscription event signed exactly the declared tolerance of 00:05:00 before now, but it read Invalid", () => Over<RefusesASignatureAtTheToleranceFixture>().AWebhookSignedExactlyAtTheToleranceReadsAsAnEvent() },
        { "Core BR-08", "ReadWebhook to read an event from a subscription event signed exactly the declared tolerance of 00:05:00 after now, but it read Invalid", () => Over<RefusesSignaturesFromTheFutureFixture>().AWebhookSignedExactlyAtTheToleranceReadsAsAnEvent() },
        { "Core BR-08", "signed exactly the declared tolerance of 00:10:00 before now, but it read Invalid", () => Over<DeclaresATenMinuteToleranceFixture>().AWebhookSignedExactlyAtTheToleranceReadsAsAnEvent() },
        { "Core BR-08", "signed exactly the declared tolerance of 00:05:00 before now, but it read Invalid", () => Over<SignsWithAnotherSecretFixture>().AWebhookSignedExactlyAtTheToleranceReadsAsAnEvent() },

        // AF-04: an authentic body that is malformed
        { "Core BR-10", "ReadWebhook to read Unreadable from the stub's malformed body signed by the fixture's signer at now, but it read Invalid", () => Over<ReadsMalformedBodiesInvalidFixture>().AnAuthenticWebhookWithAMalformedPayloadIsUnreadable() },
        { "Core BR-10", "ReadWebhook to read Unreadable from the stub's malformed body signed by the fixture's signer at now, but it read an event about no subscription", () => Over<ReadsMalformedBodiesAsEventsFixture>().AnAuthenticWebhookWithAMalformedPayloadIsUnreadable() },
        { "Core BR-10", "ReadWebhook to read Unreadable from the stub's malformed body signed by the fixture's signer at now, but it read Invalid", () => Over<SignsWithAnotherSecretFixture>().AnAuthenticWebhookWithAMalformedPayloadIsUnreadable() },

        // FR-WH-08: header names in another case
        { "Core BR-09", "ReadWebhook to read a signed subscription event the same with its header names in lower case as with the names the signer wrote, but it read Invalid", () => Over<MatchesHeaderNamesExactlyFixture>().HeaderNamesMatchInAnyCase() },
        { "Core BR-09", "ReadWebhook to read a signed subscription event the same with its header names in mixed case as with the names the signer wrote, but it read Invalid", () => Over<MissesMixedCaseHeaderNamesFixture>().HeaderNamesMatchInAnyCase() },
        { "Core BR-09", "with its header names in lower case as with the names the signer wrote, but it read another event: an event about no subscription", () => Over<DropsTheSubscriptionUnderRecasedHeadersFixture>().HeaderNamesMatchInAnyCase() },
        { "Core BR-09", "ReadWebhook to read an event from a signed subscription event with the header names the signer wrote, but it read Invalid", () => Over<SignsWithAnotherSecretFixture>().HeaderNamesMatchInAnyCase() },

        // FR-WH-09: a signature checked against another clock than the caller's
        { "Core BR-08", "ReadWebhook to read an event from a subscription event signed at 2001-09-09T01:46:40.0000000+00:00 and read with that time as now, far from the system clock, but it read Invalid", () => Over<ReadsItsOwnClockFixture>().AWebhookIsCheckedAgainstTheTimeTheCallerPasses() },

        // AF-05: reading throws, in the check that sent the webhook and in the one that sends them all
        { "Core BR-01", "ReadWebhook to answer a reading for the stub's malformed body signed by the fixture's signer at now, but it threw JsonException", () => Over<ThrowsOnMalformedBodiesFixture>().AnAuthenticWebhookWithAMalformedPayloadIsUnreadable() },
        { "Core BR-01", "ReadWebhook to answer a reading for the stub's malformed body signed by the fixture's signer, but it threw JsonException", () => Over<ThrowsOnMalformedBodiesFixture>().ReadingAWebhookNeverThrows() },
        { "Core BR-01", "ReadWebhook to answer a reading for a signed subscription event sent without its 'Fake-Signature' header, but it threw KeyNotFoundException", () => Over<ThrowsOnAMissingSignatureHeaderFixture>().AWebhookWithNoSignatureHeaderIsInvalid() },
        { "Core BR-01", "ReadWebhook to answer a reading for a subscription event with no header at all, but it threw KeyNotFoundException", () => Over<ThrowsOnAMissingSignatureHeaderFixture>().ReadingAWebhookNeverThrows() },
        { "Core BR-01", "ReadWebhook to answer a reading for a subscription event with a signature header that holds no signature, but it threw FormatException", () => Over<ThrowsOnAnUnreadableSignatureFixture>().ReadingAWebhookNeverThrows() },

        // FR-WH-10: a reading that is none of the three
        { "Core BR-10", "ReadWebhook to answer Invalid, Unreadable or an event for an empty body signed by the fixture's signer, but it answered no reading", () => Over<AnswersNoReadingToAnEmptyBodyFixture>().ReadingAWebhookNeverThrows() }
    };

    [Theory]
    [MemberData(nameof(RuleBreakingProviders))]
    public async Task GivenAProviderBreakingARule_WhenItsCheckRuns_ThenTheCheckFailsNamingTheRuleAndReadWebhook(
        string rule, string fault, Func<Task> check)
    {
        // When
        var failure = await Record.ExceptionAsync(check);

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Contains(rule, failure.Message);
        Assert.Contains(fault, failure.Message);
    }

    // Each wrong double, and the checks it must fail: every other check of the suite must pass against it.
    private static readonly Dictionary<Type, string[]> FailingChecks = new()
    {
        // Its signer and its provider do not share a secret: nothing the kit signs is authentic
        [typeof(SignsWithAnotherSecretFixture)] = [SignedAtNow, AtTheTolerance, Malformed, HeaderCase, CallersTime],
        [typeof(ReadsNoPurchaseEventFixture)] = [SignedAtNow],
        [typeof(VerifiesNoSignatureFixture)] = [AnotherSecret],
        [typeof(GivesItsOwnSignerAsAnotherSecretsFixture)] = [AnotherSecret],
        [typeof(ReadsUnsignedWebhooksFixture)] = [NoSignatureHeader],
        [typeof(ReadsUnsignedWebhooksWithSeveralHeadersFixture)] = [NoSignatureHeader],
        [typeof(NamesAHeaderItsSignerDoesNotWriteFixture)] = [NoSignatureHeader],
        // Its signer writes no header: nothing the kit sends is authentic, and there is no header to leave out
        [typeof(SignsWithNoHeaderFixture)] =
            [SignedAtNow, NoSignatureHeader, AtTheTolerance, Malformed, HeaderCase, CallersTime],
        [typeof(TakesOldSignaturesFixture)] = [BeyondBefore],
        [typeof(TakesSignaturesFromTheFutureFixture)] = [BeyondAfter],
        [typeof(DeclaresAFourMinuteToleranceFixture)] = [BeyondBefore, BeyondAfter],
        [typeof(RefusesASignatureAtTheToleranceFixture)] = [AtTheTolerance],
        [typeof(RefusesSignaturesFromTheFutureFixture)] = [AtTheTolerance],
        [typeof(DeclaresATenMinuteToleranceFixture)] = [AtTheTolerance],
        [typeof(ReadsMalformedBodiesInvalidFixture)] = [Malformed],
        [typeof(ReadsMalformedBodiesAsEventsFixture)] = [Malformed],
        [typeof(MatchesHeaderNamesExactlyFixture)] = [HeaderCase],
        [typeof(MissesMixedCaseHeaderNamesFixture)] = [HeaderCase],
        [typeof(DropsTheSubscriptionUnderRecasedHeadersFixture)] = [HeaderCase],
        [typeof(ReadsItsOwnClockFixture)] = [CallersTime],
        [typeof(ThrowsOnMalformedBodiesFixture)] = [Malformed, NeverThrows],
        [typeof(ThrowsOnAMissingSignatureHeaderFixture)] = [NoSignatureHeader, NeverThrows],
        // Only the check that sends what no other check sends meets these
        [typeof(ThrowsOnAnUnreadableSignatureFixture)] = [NeverThrows],
        [typeof(AnswersNoReadingToAnEmptyBodyFixture)] = [NeverThrows],
        // What an event says about its subscription is the subscription suite's to check, not this one's
        [typeof(DropsTheSubscriptionOfAnEventFixture)] = [],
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
        typeof(DocumentsNoSubscriptionStatusFixture),
        typeof(DocumentsOnlyCanceledSubscriptionsFixture),
        typeof(ToleratesTenMinutesFixture),
        typeof(ToleratesOneSecondFixture),
        typeof(SignsSeveralLowerCaseHeadersFixture),
        typeof(SignsWithAnotherSecretInLowerCaseFixture),
        typeof(SellsInTwoCurrenciesFixture),
        // A provider whose settings map nothing of the catalog still reads its events: nothing here needs the catalog
        typeof(UnmappedPlanFixture)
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
    public void GivenTheWebhookSuite_WhenItsChecksAreListed_ThenThereIsOneForEachRequirement()
    {
        // When / Then: FR-WH-01 to FR-WH-10
        Assert.Equal(
        [
            "AWebhookIsCheckedAgainstTheTimeTheCallerPasses",
            "AWebhookSignedASecondBeyondTheToleranceAfterNowIsInvalid",
            "AWebhookSignedASecondBeyondTheToleranceBeforeNowIsInvalid",
            "AWebhookSignedAtNowReadsAsAnEvent",
            "AWebhookSignedExactlyAtTheToleranceReadsAsAnEvent",
            "AWebhookSignedWithAnotherSecretIsInvalid",
            "AWebhookWithNoSignatureHeaderIsInvalid",
            "AnAuthenticWebhookWithAMalformedPayloadIsUnreadable",
            "HeaderNamesMatchInAnyCase",
            "ReadingAWebhookNeverThrows"
        ], Checks);
    }

    private static List<string> Checks => typeof(WebhookConformance<FakeFixture>).GetMethods()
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
        var suiteType = typeof(WebhookConformanceOver<>).MakeGenericType(fixture);
        var suite = Activator.CreateInstance(suiteType)!;
        return await Record.ExceptionAsync(() => (Task)suiteType.GetMethod(check)!.Invoke(suite, null)!);
    }

    private static WebhookConformanceOver<TFixture> Over<TFixture>()
        where TFixture : IBillingProviderFixture, new() => new();
}
