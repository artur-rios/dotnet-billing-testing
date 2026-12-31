using ArturRios.Billing.Testing.Tests.Fakes;
using Xunit.Sdk;

namespace ArturRios.Billing.Testing.Tests.Suites;

/// <summary>The subscription suite over any fixture; internal, so xUnit does not discover it.</summary>
internal sealed class SubscriptionConformanceOver<TFixture> : SubscriptionConformance<TFixture>
    where TFixture : IBillingProviderFixture, new();

/// <summary>A provider test project's derivation: the fake provider passes every subscription check.</summary>
public sealed class FakeSubscriptionConformance : SubscriptionConformance<FakeFixture>;

[Trait("Category", "Unit")]
public class SubscriptionConformanceTests
{
    [Fact]
    public async Task GivenAProviderThatNeverAnswersCanceled_WhenTheSubscriptionSuiteRuns_ThenTheCheckFailsNamingCoreBr13()
    {
        // Given: the subscription suite, derived over a fixture whose provider answers NotCanceled for a canceled one
        var suite = new SubscriptionConformanceOver<NeverAnswersCanceledFixture>();

        // When: the check of the read of a subscription runs
        var failure = await Record.ExceptionAsync(suite.OnlyADeclaredCanceledStatusIsAnsweredCanceled);

        // Then: it fails, and says which rule was broken and by which operation
        Assert.IsType<FailException>(failure);
        Assert.Contains("Core BR-13", failure.Message);
        Assert.Contains("GetSubscriptionState", failure.Message);
    }

    public static TheoryData<string, string, Func<Task>> RuleBreakingProviders => new()
    {
        // FR-SU-01: a declared status read as another state, without its raw status, or not read at all
        { "Core BR-11", "ReadWebhook to read a subscription in the state Trialing with the raw status 'trialing' from a signed event with the declared status 'trialing', but it read a subscription in the state Active with the raw status 'trialing'", () => Over<ReadsEverySubscriptionAsActiveFixture>().EveryDeclaredSubscriptionStatusMapsToItsDeclaredState() },
        { "BR-12", "ReadWebhook to read a subscription in the state Trialing with the raw status 'trialing' from a signed event with the declared status 'trialing', but it read a subscription in the state Trialing with the raw status 'TRIALING'", () => Over<NormalizesRawStatusesFixture>().EveryDeclaredSubscriptionStatusMapsToItsDeclaredState() },
        { "Core BR-11", "ReadWebhook to read a subscription in the state Paused with the raw status 'paused' from a signed event with the declared status 'paused', but it read a subscription in the state Unknown with the raw status 'paused'", () => Over<DeclaresASubscriptionStatusItDoesNotReadFixture>().EveryDeclaredSubscriptionStatusMapsToItsDeclaredState() },
        { "Core BR-11", "from a signed event with the declared status 'trialing', but it read Invalid", () => Over<SignsWithAnotherSecretFixture>().EveryDeclaredSubscriptionStatusMapsToItsDeclaredState() },
        { "Core BR-11", "from a signed event with the declared status 'trialing', but it read an event about no subscription", () => Over<DropsTheSubscriptionOfAnEventFixture>().EveryDeclaredSubscriptionStatusMapsToItsDeclaredState() },

        // AF-01: an event with a status outside the declaration
        { "Core BR-11", "ReadWebhook to read a subscription in the state Unknown with the raw status 'kit_status_", () => Over<TakesUndocumentedSubscriptionStatusesAsActiveFixture>().AnUndeclaredSubscriptionStatusIsUnknownWithItsRawStatus() },
        { "Core BR-11", "' from a signed event with that status, which the declaration does not list, but it read a subscription in the state Active with the raw status 'kit_status_", () => Over<TakesUndocumentedSubscriptionStatusesAsActiveFixture>().AnUndeclaredSubscriptionStatusIsUnknownWithItsRawStatus() },
        { "BR-12", "' from a signed event with that status, which the declaration does not list, but it read a subscription in the state Unknown with the raw status 'KIT_STATUS_", () => Over<NormalizesRawStatusesFixture>().AnUndeclaredSubscriptionStatusIsUnknownWithItsRawStatus() },
        { "Core BR-11", "which the declaration does not list, but it read Invalid", () => Over<SignsWithAnotherSecretFixture>().AnUndeclaredSubscriptionStatusIsUnknownWithItsRawStatus() },

        // FR-SU-03: a canceled subscription answered NotCanceled, another one Canceled, or a declared status not read
        { "Core BR-13", "GetSubscriptionState to answer Ok with Canceled when the stub reports the declared status 'canceled', which the declaration maps to Canceled, but it answered Ok with NotCanceled", () => Over<NeverAnswersCanceledFixture>().OnlyADeclaredCanceledStatusIsAnsweredCanceled() },
        { "Core BR-13", "GetSubscriptionState to answer Ok with NotCanceled when the stub reports the declared status 'past_due', which the declaration maps to PastDue, but it answered Ok with Canceled", () => Over<ReadsAPastDueSubscriptionAsCanceledFixture>().OnlyADeclaredCanceledStatusIsAnsweredCanceled() },
        { "Core BR-13", "GetSubscriptionState to answer Ok with NotCanceled when the stub reports the declared status 'paused', which the declaration maps to Paused, but it answered Unavailable", () => Over<DeclaresASubscriptionStatusItDoesNotReadFixture>().OnlyADeclaredCanceledStatusIsAnsweredCanceled() },
        { "Core BR-13", "GetSubscriptionState to answer Ok with NotCanceled when the stub reports the declared status 'trialing', which the declaration maps to Trialing, but it answered Unavailable", () => Over<OkAsUnavailableFixture>().OnlyADeclaredCanceledStatusIsAnsweredCanceled() },

        // AF-02: the read of a subscription whose status is outside the declaration
        { "Core BR-13", "GetSubscriptionState to answer Unavailable when the stub reports the status 'kit_status_", () => Over<TakesUndocumentedSubscriptionStatusesAsActiveFixture>().ReadingAnUndeclaredSubscriptionStatusIsUnavailable() },
        { "Core BR-13", "', which the declaration does not list, but it answered Ok with NotCanceled", () => Over<TakesUndocumentedSubscriptionStatusesAsActiveFixture>().ReadingAnUndeclaredSubscriptionStatusIsUnavailable() },

        // AF-03: an event naming a provider id that is not in the plan map
        { "Core BR-21", "ReadWebhook to report no plan code for a signed subscription event naming a provider id that is not in the plan map, but it reported the plan code 'kit-plan'", () => Over<GuessesThePlanOfAnUnmappedIdFixture>().AProviderIdOutsideThePlanMapIsReportedWithNoPlanCode() },
        { "Core BR-21", "ReadWebhook to report no plan code for a signed subscription event naming a provider id that is not in the plan map, but it read Invalid", () => Over<SignsWithAnotherSecretFixture>().AProviderIdOutsideThePlanMapIsReportedWithNoPlanCode() },
        { "Core BR-21", "ReadWebhook to report no plan code for a signed subscription event naming a provider id that is not in the plan map, but it read an event about no subscription", () => Over<DropsTheSubscriptionOfAnEventFixture>().AProviderIdOutsideThePlanMapIsReportedWithNoPlanCode() },

        // FR-SU-06: a scheduled cancellation not reported, or reported at another time
        { "Core BR-12", "ReadWebhook to report CancelsAtPeriodEnd true and CancelsAt 2026-02-14T12:00:00.0000000+00:00 for a signed event of a subscription (the status 'active') scheduled to cancel then, but it reported CancelsAtPeriodEnd false and no CancelsAt", () => Over<IgnoresScheduledCancellationsFixture>().AScheduledCancellationIsReportedWithItsTime() },
        { "Core BR-12", "scheduled to cancel then, but it reported CancelsAtPeriodEnd true and CancelsAt 2026-02-15T12:00:00.0000000+00:00", () => Over<ReportsAnotherCancellationTimeFixture>().AScheduledCancellationIsReportedWithItsTime() },
        { "Core BR-12", "scheduled to cancel then, but it reported CancelsAtPeriodEnd true and no CancelsAt", () => Over<SetsToCancelWithoutSayingWhenFixture>().AScheduledCancellationIsReportedWithItsTime() },
        { "Core BR-12", "scheduled to cancel then, but it read Invalid", () => Over<SignsWithAnotherSecretFixture>().AScheduledCancellationIsReportedWithItsTime() },
        { "Core BR-12", "scheduled to cancel then, but it read an event about no subscription", () => Over<DropsTheSubscriptionOfAnEventFixture>().AScheduledCancellationIsReportedWithItsTime() },
        // The event carries a declared Active status, else the first that is not Canceled, else the first, else one of the kit's own
        { "Core BR-12", "for a signed event of a subscription (the status 'past_due') scheduled to cancel then", () => Over<IgnoresScheduledCancellationsWithNoActiveStatusFixture>().AScheduledCancellationIsReportedWithItsTime() },
        { "Core BR-12", "for a signed event of a subscription (the status 'canceled') scheduled to cancel then", () => Over<IgnoresScheduledCancellationsWithOnlyCanceledFixture>().AScheduledCancellationIsReportedWithItsTime() },
        { "Core BR-12", "for a signed event of a subscription (the status 'kit_status_", () => Over<IgnoresScheduledCancellationsWithNoStatusFixture>().AScheduledCancellationIsReportedWithItsTime() },

        // AF-04: a plan change to a plan code that is not in the plan map
        { "Core BR-20", "ChangePlan to a plan code that is not in the plan map to be Rejected with billing.unknown_plan, but it answered Ok with true", () => Over<ChangesToUnmappedPlansFixture>().APlanChangeToAnUnmappedPlanCodeIsRejectedBeforeAnyStubCall() },
        { "Core BR-20", "ChangePlan to a plan code that is not in the plan map to reach no stub call, but the stub received ChangePlan", () => Over<CallsBeforeRefusingRequestsFixture>().APlanChangeToAnUnmappedPlanCodeIsRejectedBeforeAnyStubCall() },
        { "BR-29", "ChangePlan to a plan code that is not in the plan map to be Rejected with billing.unknown_plan, but it answered Rejected with fake_invalid_request", () => Over<RefusesWithItsOwnCodesFixture>().APlanChangeToAnUnmappedPlanCodeIsRejectedBeforeAnyStubCall() },

        // AF-05: a quantity change to a quantity below one
        { "Core BR-17", "ChangeQuantity to a quantity of 0 to be Rejected with billing.quantity_invalid, but it answered Ok with true", () => Over<AcceptsAQuantityOfZeroFixture>().AQuantityChangeBelowOneIsRejectedBeforeAnyStubCall() },
        { "Core BR-17", "ChangeQuantity to a quantity of 0 to be Rejected with billing.quantity_invalid, but it answered Ok with true", () => Over<AnswersQuantityChangesLocallyFixture>().AQuantityChangeBelowOneIsRejectedBeforeAnyStubCall() },
        { "Core BR-17", "ChangeQuantity to a quantity of 0 to reach no stub call, but the stub received ChangeQuantity", () => Over<CallsBeforeRefusingRequestsFixture>().AQuantityChangeBelowOneIsRejectedBeforeAnyStubCall() },
        { "BR-29", "ChangeQuantity to a quantity of 0 to be Rejected with billing.quantity_invalid, but it answered Rejected with fake_invalid_request", () => Over<RefusesWithItsOwnCodesFixture>().AQuantityChangeBelowOneIsRejectedBeforeAnyStubCall() },

        // FR-SU-09: a cancellation the stub accepts that is not answered Ok
        { "Core BR-49", "CancelSubscription to answer Ok with true when the stub accepts the cancellation, but it answered Unavailable", () => Over<OkAsUnavailableFixture>().CancelingASubscriptionAnswersOkWhenTheStubAccepts() },
        { "Core BR-49", "CancelSubscription to answer Ok with true when the stub accepts the cancellation, but it answered Ok with false", () => Over<AnswersFalseToChangesFixture>().CancelingASubscriptionAnswersOkWhenTheStubAccepts() },

        // AF-07: a cancellation that does not reach the stub with the timing asked, or is not answered Ok
        { "Core BR-49", "a cancellation asked AtPeriodEnd to reach the stub as a CancelSubscription call with that timing, but the stub saw Immediately", () => Over<CancelsImmediatelyWhateverTheTimingFixture>().ACancellationReachesTheStubWithTheTimingAsked() },
        { "Core BR-49", "a cancellation asked Immediately to reach the stub as a CancelSubscription call with that timing, but the stub saw no timing", () => Over<SendsNoCancellationTimingFixture>().ACancellationReachesTheStubWithTheTimingAsked() },
        { "Core BR-49", "a cancellation asked Immediately to reach the stub as a CancelSubscription call with that timing, but the stub received no CancelSubscription call, the provider having answered Ok with true", () => Over<AnswersCancellationsLocallyFixture>().ACancellationReachesTheStubWithTheTimingAsked() },
        { "Core BR-49", "CancelSubscription asked Immediately to answer Ok with true when the stub accepts the cancellation, but it answered Unavailable", () => Over<OkAsUnavailableFixture>().ACancellationReachesTheStubWithTheTimingAsked() },
        { "Core BR-49", "CancelSubscription asked Immediately to answer Ok with true when the stub accepts the cancellation, but it answered Ok with false", () => Over<AnswersFalseToChangesFixture>().ACancellationReachesTheStubWithTheTimingAsked() },

        // AF-06: an operation, or the reading of an event, that throws fails under core BR-01, whatever the check asserts
        { "Core BR-01", "ReadWebhook to answer a reading for a signed subscription event with a status the declaration does not list, but it threw InvalidOperationException", () => Over<ThrowsOnUndocumentedStatusesFixture>().AnUndeclaredSubscriptionStatusIsUnknownWithItsRawStatus() },
        { "Core BR-01", "GetSubscriptionState to answer a billing result when the stub reports the status 'kit_status_", () => Over<ThrowsOnUndocumentedStatusesFixture>().ReadingAnUndeclaredSubscriptionStatusIsUnavailable() },
        { "Core BR-01", "', but it threw InvalidOperationException", () => Over<ThrowsOnUndocumentedStatusesFixture>().ReadingAnUndeclaredSubscriptionStatusIsUnavailable() },
        { "Core BR-01", "CancelSubscription to answer a billing result when asked to cancel AtPeriodEnd and the stub accepts the cancellation, but it threw NotSupportedException", () => Over<ThrowsOnAPeriodEndCancellationFixture>().ACancellationReachesTheStubWithTheTimingAsked() }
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
        // A documented status read wrongly does not make an undocumented one a guess, and the other way round
        { "the undeclared-status check", () => Over<ReadsEverySubscriptionAsActiveFixture>().AnUndeclaredSubscriptionStatusIsUnknownWithItsRawStatus() },
        { "the declared-status check", () => Over<TakesUndocumentedSubscriptionStatusesAsActiveFixture>().EveryDeclaredSubscriptionStatusMapsToItsDeclaredState() },
        { "the declared-status check", () => Over<ThrowsOnUndocumentedStatusesFixture>().EveryDeclaredSubscriptionStatusMapsToItsDeclaredState() },
        // What an event says and what the read of a subscription answers are checked apart
        { "the read of a declared status", () => Over<ReadsEverySubscriptionAsActiveFixture>().OnlyADeclaredCanceledStatusIsAnsweredCanceled() },
        { "the declared-status check", () => Over<NeverAnswersCanceledFixture>().EveryDeclaredSubscriptionStatusMapsToItsDeclaredState() },
        { "the read of a declared status", () => Over<TakesUndocumentedSubscriptionStatusesAsActiveFixture>().OnlyADeclaredCanceledStatusIsAnsweredCanceled() },
        { "the read of an undeclared status", () => Over<NeverAnswersCanceledFixture>().ReadingAnUndeclaredSubscriptionStatusIsUnavailable() },
        { "the read of an undeclared status", () => Over<ReadsAPastDueSubscriptionAsCanceledFixture>().ReadingAnUndeclaredSubscriptionStatusIsUnavailable() },
        // The plan code, the scheduled cancellation and the state of an event each have their own check
        { "the declared-status check", () => Over<GuessesThePlanOfAnUnmappedIdFixture>().EveryDeclaredSubscriptionStatusMapsToItsDeclaredState() },
        { "the scheduled-cancellation check", () => Over<GuessesThePlanOfAnUnmappedIdFixture>().AScheduledCancellationIsReportedWithItsTime() },
        { "the declared-status check", () => Over<IgnoresScheduledCancellationsFixture>().EveryDeclaredSubscriptionStatusMapsToItsDeclaredState() },
        { "the plan map check", () => Over<IgnoresScheduledCancellationsFixture>().AProviderIdOutsideThePlanMapIsReportedWithNoPlanCode() },
        { "the plan map check", () => Over<ReadsEverySubscriptionAsActiveFixture>().AProviderIdOutsideThePlanMapIsReportedWithNoPlanCode() },
        // Each refusal has its own check
        { "the quantity check", () => Over<ChangesToUnmappedPlansFixture>().AQuantityChangeBelowOneIsRejectedBeforeAnyStubCall() },
        { "the plan change check", () => Over<AcceptsAQuantityOfZeroFixture>().APlanChangeToAnUnmappedPlanCodeIsRejectedBeforeAnyStubCall() },
        { "the plan change check", () => Over<AnswersQuantityChangesLocallyFixture>().APlanChangeToAnUnmappedPlanCodeIsRejectedBeforeAnyStubCall() },
        // A provider that cancels at once whatever it is asked still answers Ok to a cancellation the stub accepts
        { "the accepted-cancellation check", () => Over<CancelsImmediatelyWhateverTheTimingFixture>().CancelingASubscriptionAnswersOkWhenTheStubAccepts() },
        { "the accepted-cancellation check", () => Over<SendsNoCancellationTimingFixture>().CancelingASubscriptionAnswersOkWhenTheStubAccepts() },
        { "the accepted-cancellation check", () => Over<ThrowsOnAPeriodEndCancellationFixture>().CancelingASubscriptionAnswersOkWhenTheStubAccepts() },
        // A provider whose settings map no plan reports no plan code and refuses every plan change: nothing here needs the catalog
        { "the declared-status check", () => Over<UnmappedPlanFixture>().EveryDeclaredSubscriptionStatusMapsToItsDeclaredState() },
        { "the plan map check", () => Over<UnmappedPlanFixture>().AProviderIdOutsideThePlanMapIsReportedWithNoPlanCode() },
        { "the plan change check", () => Over<UnmappedPlanFixture>().APlanChangeToAnUnmappedPlanCodeIsRejectedBeforeAnyStubCall() }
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
        ["the conforming provider"] = typeof(SubscriptionConformanceOver<FakeFixture>),
        ["a second configuration"] = typeof(SubscriptionConformanceOver<SecondConfigurationFixture>),
        ["a provider declared to take no idempotency key"] = typeof(SubscriptionConformanceOver<TakesNoKeysFixture>),
        ["a provider that documents no subscription status"] =
            typeof(SubscriptionConformanceOver<DocumentsNoSubscriptionStatusFixture>),
        ["a provider that documents no active subscription"] =
            typeof(SubscriptionConformanceOver<DocumentsNoActiveSubscriptionFixture>),
        ["a provider that documents canceled subscriptions only"] =
            typeof(SubscriptionConformanceOver<DocumentsOnlyCanceledSubscriptionsFixture>)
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
    public void GivenTheSubscriptionSuite_WhenItsChecksAreListed_ThenThereIsOneForEachRequirement()
    {
        // When / Then: FR-SU-01 to FR-SU-10
        Assert.Equal(
        [
            "ACancellationReachesTheStubWithTheTimingAsked",
            "APlanChangeToAnUnmappedPlanCodeIsRejectedBeforeAnyStubCall",
            "AProviderIdOutsideThePlanMapIsReportedWithNoPlanCode",
            "AQuantityChangeBelowOneIsRejectedBeforeAnyStubCall",
            "AScheduledCancellationIsReportedWithItsTime",
            "AnUndeclaredSubscriptionStatusIsUnknownWithItsRawStatus",
            "CancelingASubscriptionAnswersOkWhenTheStubAccepts",
            "EveryDeclaredSubscriptionStatusMapsToItsDeclaredState",
            "OnlyADeclaredCanceledStatusIsAnsweredCanceled",
            "ReadingAnUndeclaredSubscriptionStatusIsUnavailable"
        ], Checks);
    }

    private static List<string> Checks => typeof(SubscriptionConformance<FakeFixture>).GetMethods()
        .Where(method => method.GetCustomAttributes(typeof(FactAttribute), true).Length > 0)
        .Select(method => method.Name).Order(StringComparer.Ordinal).ToList();

    private static SubscriptionConformanceOver<TFixture> Over<TFixture>()
        where TFixture : IBillingProviderFixture, new() => new();
}
