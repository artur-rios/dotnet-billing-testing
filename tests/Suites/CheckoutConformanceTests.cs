using ArturRios.Billing.Testing.Tests.Fakes;
using Xunit.Sdk;

namespace ArturRios.Billing.Testing.Tests.Suites;

/// <summary>The checkout suite over any fixture; internal, so xUnit does not discover it.</summary>
internal sealed class CheckoutConformanceOver<TFixture> : CheckoutConformance<TFixture>
    where TFixture : IBillingProviderFixture, new();

/// <summary>A provider test project's derivation: the fake provider passes every checkout check.</summary>
public sealed class FakeCheckoutConformance : CheckoutConformance<FakeFixture>;

[Trait("Category", "Unit")]
public class CheckoutConformanceTests
{
    [Fact]
    public async Task GivenAProviderThatCancelsAPaidCheckout_WhenTheCheckoutSuiteRuns_ThenTheCheckFailsNamingCoreBr14()
    {
        // Given: the checkout suite, derived over a fixture whose provider cancels a checkout that was paid
        var suite = new CheckoutConformanceOver<CancelsPaidCheckoutsFixture>();

        // When: the paid-checkout check runs
        var failure = await Record.ExceptionAsync(suite.CancelingAPaidCheckoutAnswersAlreadyPaid);

        // Then: it fails, and says which rule was broken and by which operation
        Assert.IsType<FailException>(failure);
        Assert.Contains("Core BR-14", failure.Message);
        Assert.Contains("CancelCheckout", failure.Message);
    }

    public static TheoryData<string, string, Func<Task>> RuleBreakingProviders => new()
    {
        // FR-CK-01: a hosted checkout without its address
        { "Core BR-19", "CreateCheckout in the declared Hosted style to answer Ok with a session carrying a Url when the stub answers Ok, but it answered Ok with a session carrying no Url", () => Over<OpensHostedCheckoutsWithoutAUrlFixture>().AHostedCheckoutReturnsASessionWithAUrl() },
        { "Core BR-19", "CreateCheckout in the declared Hosted style to answer Ok with a session carrying a Url when the stub answers Ok, but it answered Ok with no value", () => Over<OkWithoutValueFixture>().AHostedCheckoutReturnsASessionWithAUrl() },
        { "Core BR-19", "CreateCheckout in the declared Hosted style to answer Ok with a session carrying a Url when the stub answers Ok, but it answered Unavailable", () => Over<OkAsUnavailableFixture>().AHostedCheckoutReturnsASessionWithAUrl() },

        // FR-CK-02: a declared embedded style the provider does not open
        { "Core BR-19", "CreateCheckout in the declared Embedded style to answer Ok with a session carrying a Url or a client secret when the stub answers Ok, but it answered Rejected with billing.style_not_supported", () => Over<DeclaresAStyleItDoesNotOpenFixture>().AnEmbeddedCheckoutReturnsASessionWithAUrlOrAClientSecret() },

        // AF-01: a style the provider does not declare
        { "Core BR-19", "CreateCheckout for a checkout in the undeclared Embedded style to be Rejected with billing.style_not_supported, but it answered Ok with a CheckoutSession", () => Over<OpensAnUndeclaredStyleFixture>().AnUndeclaredStyleIsRejectedBeforeAnyStubCall() },
        { "Core BR-19", "CreateCheckout for a checkout in the undeclared Embedded style to reach no stub call, but the stub received CreateCheckout", () => Over<CallsBeforeRefusingRequestsFixture>().AnUndeclaredStyleIsRejectedBeforeAnyStubCall() },
        { "Core BR-19", "to be Rejected with billing.style_not_supported, but it answered Rejected with fake_invalid_request", () => Over<RefusesWithItsOwnCodesFixture>().AnUndeclaredStyleIsRejectedBeforeAnyStubCall() },

        // AF-02: a coupon code that is not in the coupon map
        { "Core BR-18", "CreateCheckout for a checkout with a coupon code that is not in the coupon map to be Rejected with billing.unknown_coupon, but it answered Ok with a CheckoutSession", () => Over<IgnoresUnknownCouponsFixture>().AnUnknownCouponIsRejectedBeforeAnyStubCall() },
        { "Core BR-18", "CreateCheckout for a checkout with a coupon code that is not in the coupon map to reach no stub call, but the stub received CreateCheckout", () => Over<CallsBeforeRefusingRequestsFixture>().AnUnknownCouponIsRejectedBeforeAnyStubCall() },
        { "BR-29", "to be Rejected with billing.unknown_coupon, but it answered Rejected with fake_invalid_request", () => Over<RefusesWithItsOwnCodesFixture>().AnUnknownCouponIsRejectedBeforeAnyStubCall() },

        // AF-03: a reference longer than 200 characters
        { "Core BR-04", "CreateCheckout for a checkout with a reference of 201 characters to be Rejected with billing.reference_too_long, but it answered Ok with a CheckoutSession", () => Over<AcceptsA201CharacterReferenceFixture>().AReferenceOver200CharactersIsRejectedBeforeAnyStubCall() },
        { "Core BR-04", "CreateCheckout for a checkout with a reference of 201 characters to reach no stub call, but the stub received CreateCheckout", () => Over<CallsBeforeRefusingRequestsFixture>().AReferenceOver200CharactersIsRejectedBeforeAnyStubCall() },
        { "BR-29", "to be Rejected with billing.reference_too_long, but it answered Rejected with fake_invalid_request", () => Over<RefusesWithItsOwnCodesFixture>().AReferenceOver200CharactersIsRejectedBeforeAnyStubCall() },

        // AF-04: a quantity below one
        { "Core BR-17", "CreateCheckout for a checkout with a quantity of 0 to be Rejected with billing.quantity_invalid, but it answered Ok with a CheckoutSession", () => Over<AcceptsAQuantityOfZeroFixture>().AQuantityBelowOneIsRejectedBeforeAnyStubCall() },
        { "Core BR-17", "CreateCheckout for a checkout with a quantity of 0 to reach no stub call, but the stub received CreateCheckout", () => Over<CallsBeforeRefusingRequestsFixture>().AQuantityBelowOneIsRejectedBeforeAnyStubCall() },
        { "BR-29", "to be Rejected with billing.quantity_invalid, but it answered Rejected with fake_invalid_request", () => Over<RefusesWithItsOwnCodesFixture>().AQuantityBelowOneIsRejectedBeforeAnyStubCall() },

        // AF-05: a plan or product code that is not in the plan map
        { "Core BR-20", "CreateCheckout for a subscription checkout for a plan code that is not in the plan map to be Rejected with billing.unknown_plan, but it answered Ok with a CheckoutSession", () => Over<SellsUnmappedCodesFixture>().UnmappedPlanAndProductCodesAreRejectedBeforeAnyStubCall() },
        { "Core BR-20", "CreateCheckout for a purchase checkout for a product code that is not in the plan map to be Rejected with billing.unknown_product, but it answered Rejected with billing.unknown_plan", () => Over<ReportsAnUnknownProductAsAnUnknownPlanFixture>().UnmappedPlanAndProductCodesAreRejectedBeforeAnyStubCall() },
        { "Core BR-20", "CreateCheckout for a subscription checkout for a plan code that is not in the plan map to reach no stub call, but the stub received CreateCheckout", () => Over<CallsBeforeRefusingRequestsFixture>().UnmappedPlanAndProductCodesAreRejectedBeforeAnyStubCall() },
        { "BR-29", "to be Rejected with billing.unknown_plan, but it answered Rejected with fake_invalid_request", () => Over<RefusesWithItsOwnCodesFixture>().UnmappedPlanAndProductCodesAreRejectedBeforeAnyStubCall() },

        // FR-CK-08: a declared checkout status read as another state, without its raw status, or not read at all
        { "Core BR-15", "GetCheckoutState to answer Ok with Paid and the raw status 'complete' when the stub reports the declared status 'complete', but it answered Ok with Open and the raw status 'complete'", () => Over<ReadsEveryCheckoutAsOpenFixture>().EveryDeclaredCheckoutStatusMapsToItsDeclaredState() },
        { "Core BR-15", "GetCheckoutState to answer Ok with Open and the raw status 'open' when the stub reports the declared status 'open', but it answered Ok with Open and the raw status 'OPEN'", () => Over<NormalizesRawStatusesFixture>().EveryDeclaredCheckoutStatusMapsToItsDeclaredState() },
        { "Core BR-15", "GetCheckoutState to answer Ok with Processing and the raw status 'pending' when the stub reports the declared status 'pending', but it answered Unavailable", () => Over<DeclaresAStatusItDoesNotReadFixture>().EveryDeclaredCheckoutStatusMapsToItsDeclaredState() },
        { "Core BR-15", "GetCheckoutState to answer Ok with Open and the raw status 'open' when the stub reports the declared status 'open', but it answered Ok with no value", () => Over<OkWithoutValueFixture>().EveryDeclaredCheckoutStatusMapsToItsDeclaredState() },

        // AF-06: a checkout status outside the declaration
        { "Core BR-15", "GetCheckoutState to answer Unavailable when the stub reports the status 'kit_status_", () => Over<GuessesUndocumentedStatusesFixture>().AnUndeclaredCheckoutStatusIsUnavailable() },
        { "Core BR-15", "', which the declaration does not list, but it answered Ok with Open and the raw status 'kit_status_", () => Over<GuessesUndocumentedStatusesFixture>().AnUndeclaredCheckoutStatusIsUnavailable() },
        { "Core BR-15", "', which the declaration does not list, but it answered Rejected with fake_unknown_status", () => Over<RejectsUndocumentedStatusesFixture>().AnUndeclaredCheckoutStatusIsUnavailable() },

        // FR-CK-10: a provider declared able to cancel that does not cancel an open checkout
        { "Core BR-14", "CancelCheckout to answer Ok with Canceled when the stub reports an open checkout (the status 'open'), since the declaration says the provider can cancel a checkout, but it answered Ok with NotCancelable until 2026-01-16T11:00:00.0000000+00:00", () => Over<UndeclaredCannotCancelFixture>().AnOpenCheckoutIsCanceledByAProviderDeclaredAbleToCancel() },
        { "Core BR-14", "CancelCheckout to answer Ok with Canceled when the stub reports an open checkout (the status 'open'), since the declaration says the provider can cancel a checkout, but it answered Unavailable", () => Over<OkAsUnavailableFixture>().AnOpenCheckoutIsCanceledByAProviderDeclaredAbleToCancel() },

        // FR-CK-11: a provider declared unable to cancel that cancels, or reports another expiry than the stub's
        { "Core BR-14", "CancelCheckout to answer Ok with NotCancelable until 2026-01-16T11:00:00.0000000+00:00 when the stub reports an open checkout (the status 'open') that expires then, since the declaration says the provider cannot cancel a checkout, but it answered Ok with Canceled", () => Over<DeclaredUnableToCancelButCancelsFixture>().AnOpenCheckoutIsNotCancelableUntilItsExpiryForAProviderDeclaredUnableToCancel() },
        { "Core BR-14", "since the declaration says the provider cannot cancel a checkout, but it answered Ok with NotCancelable until 2026-01-16T13:00:00.0000000+00:00", () => Over<InventsTheExpiryFixture>().AnOpenCheckoutIsNotCancelableUntilItsExpiryForAProviderDeclaredUnableToCancel() },

        // FR-CK-12: an expired checkout that does not answer AlreadyExpired
        { "Core BR-14", "CancelCheckout to answer Ok with AlreadyExpired when the stub reports an expired checkout (the status 'expired'), but it answered Ok with Canceled", () => Over<CancelsExpiredCheckoutsFixture>().CancelingAnExpiredCheckoutAnswersAlreadyExpired() },
        { "Core BR-14", "CancelCheckout to answer Ok with AlreadyExpired when the stub reports an expired checkout (the status 'expired'), but it answered Ok with NotCancelable until 2026-01-15T11:00:00.0000000+00:00", () => Over<NotCancelableWhateverTheStatusFixture>().CancelingAnExpiredCheckoutAnswersAlreadyExpired() },

        // FR-CK-13: a paid checkout that does not answer AlreadyPaid
        { "Core BR-14", "CancelCheckout to answer Ok with AlreadyPaid when the stub reports a paid checkout (the status 'complete'), but it answered Ok with Canceled", () => Over<CancelsPaidCheckoutsFixture>().CancelingAPaidCheckoutAnswersAlreadyPaid() },
        { "Core BR-14", "CancelCheckout to answer Ok with AlreadyPaid when the stub reports a paid checkout (the status 'complete'), but it answered Ok with NotCancelable until ", () => Over<NotCancelableWhateverTheStatusFixture>().CancelingAPaidCheckoutAnswersAlreadyPaid() },
        { "Core BR-14", "CancelCheckout to answer Ok with AlreadyPaid when the stub reports a paid checkout (the status 'complete'), but it answered Ok with no value", () => Over<OkWithoutValueFixture>().CancelingAPaidCheckoutAnswersAlreadyPaid() },

        // AF-08: a malformed customer email, and a well-formed one that does not reach the stub
        { "Core BR-48", "CreateCheckout for a checkout with a malformed customer email to be Rejected with billing.email_invalid, but it answered Ok with a CheckoutSession", () => Over<SkipsEmailValidationFixture>().AMalformedCustomerEmailIsRejectedBeforeAnyStubCall() },
        { "Core BR-48", "CreateCheckout for a checkout with a malformed customer email to reach no stub call, but the stub received CreateCheckout", () => Over<CallsBeforeRefusingRequestsFixture>().AMalformedCustomerEmailIsRejectedBeforeAnyStubCall() },
        { "Core BR-48", "to be Rejected with billing.email_invalid, but it answered Rejected with fake_invalid_request", () => Over<RefusesWithItsOwnCodesFixture>().AMalformedCustomerEmailIsRejectedBeforeAnyStubCall() },
        { "Core BR-48", "the customer email of a checkout with no customer id to reach the stub with CreateCheckout, but the stub saw no customer email", () => Over<DropsTheCustomerEmailFixture>().ACustomerEmailWithNoCustomerIdReachesTheStub() },
        { "Core BR-48", "the customer email of a checkout with no customer id to reach the stub with CreateCheckout, but the stub saw another email", () => Over<SendsAnotherEmailFixture>().ACustomerEmailWithNoCustomerIdReachesTheStub() },
        { "Core BR-48", "the customer email of a checkout with no customer id to reach the stub with CreateCheckout, but the stub received no CreateCheckout call, the provider having answered Rejected with billing.email_invalid", () => Over<RefusesEveryEmailFixture>().ACustomerEmailWithNoCustomerIdReachesTheStub() },

        // AF-07: an operation that throws fails under core BR-01, whatever the check asserts
        { "Core BR-01", "GetCheckoutState to answer a billing result when the stub reports the status 'kit_status_", () => Over<ThrowsOnUndocumentedStatusesFixture>().AnUndeclaredCheckoutStatusIsUnavailable() },
        { "Core BR-01", "', but it threw InvalidOperationException", () => Over<ThrowsOnUndocumentedStatusesFixture>().AnUndeclaredCheckoutStatusIsUnavailable() },

        // UC-01 AF-03: a catalog code the settings do not map
        { "FR-PL-08", "'kit-plan'", () => Over<UnmappedPlanFixture>().AHostedCheckoutReturnsASessionWithAUrl() },
        { "FR-PL-08", "'kit-plan'", () => Over<UnmappedPlanFixture>().AnUnknownCouponIsRejectedBeforeAnyStubCall() },
        { "FR-PL-08", "'kit-plan'", () => Over<UnmappedPlanFixture>().AMalformedCustomerEmailIsRejectedBeforeAnyStubCall() },
        { "FR-PL-08", "'kit-plan'", () => Over<UnmappedPlanFixture>().ACustomerEmailWithNoCustomerIdReachesTheStub() }
    };

    [Theory]
    [MemberData(nameof(RuleBreakingProviders))]
    public async Task GivenAProviderBreakingARule_WhenItsCheckRuns_ThenTheCheckFailsNamingTheRule(string rule,
        string fault, Func<Task> check)
    {
        // When
        var failure = await Record.ExceptionAsync(check);

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Contains(rule, failure.Message);
        Assert.Contains(fault, failure.Message);
    }

    public static TheoryData<string, Func<Task>> ChecksAnotherRuleDoesNotFail => new()
    {
        // Each refusal has its own check
        { "the reference check", () => Over<IgnoresUnknownCouponsFixture>().AReferenceOver200CharactersIsRejectedBeforeAnyStubCall() },
        { "the quantity check", () => Over<AcceptsA201CharacterReferenceFixture>().AQuantityBelowOneIsRejectedBeforeAnyStubCall() },
        { "the coupon check", () => Over<AcceptsAQuantityOfZeroFixture>().AnUnknownCouponIsRejectedBeforeAnyStubCall() },
        { "the email check", () => Over<SellsUnmappedCodesFixture>().AMalformedCustomerEmailIsRejectedBeforeAnyStubCall() },
        { "the plan map check", () => Over<SkipsEmailValidationFixture>().UnmappedPlanAndProductCodesAreRejectedBeforeAnyStubCall() },
        // A provider that checks no email still passes a well-formed one, and one that drops it still refuses a malformed one
        { "the email-reaches-the-stub check", () => Over<SkipsEmailValidationFixture>().ACustomerEmailWithNoCustomerIdReachesTheStub() },
        { "the malformed-email check", () => Over<DropsTheCustomerEmailFixture>().AMalformedCustomerEmailIsRejectedBeforeAnyStubCall() },
        // A reference, a quantity and a code of its own are refused before the catalog is looked at
        { "the reference check", () => Over<UnmappedPlanFixture>().AReferenceOver200CharactersIsRejectedBeforeAnyStubCall() },
        { "the quantity check", () => Over<UnmappedPlanFixture>().AQuantityBelowOneIsRejectedBeforeAnyStubCall() },
        { "the plan map check", () => Over<UnmappedPlanFixture>().UnmappedPlanAndProductCodesAreRejectedBeforeAnyStubCall() },
        // A status read wrongly does not make an undocumented one a guess, and the other way round
        { "the undeclared-status check", () => Over<ReadsEveryCheckoutAsOpenFixture>().AnUndeclaredCheckoutStatusIsUnavailable() },
        { "the declared-status check", () => Over<GuessesUndocumentedStatusesFixture>().EveryDeclaredCheckoutStatusMapsToItsDeclaredState() },
        // A provider that cancels no open checkout, against its declaration, still says an expired or a paid one is so
        { "the expired-checkout check", () => Over<UndeclaredCannotCancelFixture>().CancelingAnExpiredCheckoutAnswersAlreadyExpired() },
        { "the paid-checkout check", () => Over<UndeclaredCannotCancelFixture>().CancelingAPaidCheckoutAnswersAlreadyPaid() },
        { "the paid-checkout check", () => Over<CancelsExpiredCheckoutsFixture>().CancelingAPaidCheckoutAnswersAlreadyPaid() },
        { "the expired-checkout check", () => Over<CancelsPaidCheckoutsFixture>().CancelingAnExpiredCheckoutAnswersAlreadyExpired() },
        // Each declaration has its own open-checkout check: the other one has nothing to assert
        { "the open-checkout check of a provider declared unable to cancel", () => Over<UndeclaredCannotCancelFixture>().AnOpenCheckoutIsNotCancelableUntilItsExpiryForAProviderDeclaredUnableToCancel() },
        { "the open-checkout check of a provider declared able to cancel", () => Over<DeclaredUnableToCancelButCancelsFixture>().AnOpenCheckoutIsCanceledByAProviderDeclaredAbleToCancel() },
        // A style the declaration lists is never asked to be refused
        { "the undeclared-style check", () => Over<DeclaresAStyleItDoesNotOpenFixture>().AnUndeclaredStyleIsRejectedBeforeAnyStubCall() },
        { "the hosted check", () => Over<DeclaresAStyleItDoesNotOpenFixture>().AHostedCheckoutReturnsASessionWithAUrl() }
    };

    [Theory]
    [MemberData(nameof(ChecksAnotherRuleDoesNotFail))]
    public async Task GivenAProviderBreakingOneRule_WhenACheckOfAnotherRuleRuns_ThenItPasses(string check,
        Func<Task> run)
    {
        // When
        var failure = await Record.ExceptionAsync(run);

        // Then
        Assert.True(failure is null, $"{check} failed: {failure?.Message}");
    }

    private static readonly Dictionary<string, Type> DeclaredVariants = new()
    {
        ["the conforming provider"] = typeof(CheckoutConformanceOver<FakeFixture>),
        ["a second configuration"] = typeof(CheckoutConformanceOver<SecondConfigurationFixture>),
        ["a provider declared to open embedded checkouts only"] =
            typeof(CheckoutConformanceOver<EmbeddedCheckoutFixture>),
        ["a provider whose embedded checkout carries an address"] =
            typeof(CheckoutConformanceOver<EmbeddedWithAUrlFixture>),
        ["a provider declared to open both styles"] = typeof(CheckoutConformanceOver<HostedAndEmbeddedFixture>),
        ["a provider declared unable to cancel a checkout"] =
            typeof(CheckoutConformanceOver<CannotCancelCheckoutFixture>),
        ["a provider that documents no expired and no paid checkout"] =
            typeof(CheckoutConformanceOver<DocumentsOnlyOpenCheckoutsFixture>),
        ["a provider that documents no open checkout"] =
            typeof(CheckoutConformanceOver<DocumentsNoOpenCheckoutFixture>)
    };

    public static TheoryData<string, string> DeclaredVariantChecks
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var variant in DeclaredVariants.Keys)
            {
                foreach (var check in Checks)
                {
                    data.Add(variant, check);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(DeclaredVariantChecks))]
    public async Task GivenAProviderKeepingTheContractAsItDeclares_WhenACheckRuns_ThenItPasses(string variant,
        string check)
    {
        // Given
        var suiteType = DeclaredVariants[variant];
        var suite = Activator.CreateInstance(suiteType)!;

        // When
        var failure = await Record.ExceptionAsync(() => (Task)suiteType.GetMethod(check)!.Invoke(suite, null)!);

        // Then
        Assert.Null(failure);
    }

    [Fact]
    public void GivenTheCheckoutSuite_WhenItsChecksAreListed_ThenThereIsOneForEachRequirement()
    {
        // When / Then: FR-CK-01 to FR-CK-15
        Assert.Equal(
        [
            "ACustomerEmailWithNoCustomerIdReachesTheStub",
            "AHostedCheckoutReturnsASessionWithAUrl",
            "AMalformedCustomerEmailIsRejectedBeforeAnyStubCall",
            "AQuantityBelowOneIsRejectedBeforeAnyStubCall",
            "AReferenceOver200CharactersIsRejectedBeforeAnyStubCall",
            "AnEmbeddedCheckoutReturnsASessionWithAUrlOrAClientSecret",
            "AnOpenCheckoutIsCanceledByAProviderDeclaredAbleToCancel",
            "AnOpenCheckoutIsNotCancelableUntilItsExpiryForAProviderDeclaredUnableToCancel",
            "AnUndeclaredCheckoutStatusIsUnavailable",
            "AnUndeclaredStyleIsRejectedBeforeAnyStubCall",
            "AnUnknownCouponIsRejectedBeforeAnyStubCall",
            "CancelingAPaidCheckoutAnswersAlreadyPaid",
            "CancelingAnExpiredCheckoutAnswersAlreadyExpired",
            "EveryDeclaredCheckoutStatusMapsToItsDeclaredState",
            "UnmappedPlanAndProductCodesAreRejectedBeforeAnyStubCall"
        ], Checks);
    }

    private static List<string> Checks => typeof(CheckoutConformance<FakeFixture>).GetMethods()
        .Where(method => method.GetCustomAttributes(typeof(FactAttribute), true).Length > 0)
        .Select(method => method.Name).Order(StringComparer.Ordinal).ToList();

    private static CheckoutConformanceOver<TFixture> Over<TFixture>()
        where TFixture : IBillingProviderFixture, new() => new();
}
