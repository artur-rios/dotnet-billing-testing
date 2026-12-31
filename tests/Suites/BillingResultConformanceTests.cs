using ArturRios.Billing.Testing.Tests.Fakes;
using Xunit.Sdk;

namespace ArturRios.Billing.Testing.Tests.Suites;

/// <summary>The result suite over any fixture; internal, so xUnit does not discover it.</summary>
internal sealed class BillingResultConformanceOver<TFixture> : BillingResultConformance<TFixture>
    where TFixture : IBillingProviderFixture, new();

/// <summary>A provider test project's derivation: the fake provider passes every result check.</summary>
public sealed class FakeBillingResultConformance : BillingResultConformance<FakeFixture>;

[Trait("Category", "Unit")]
public class BillingResultConformanceTests
{
    [Fact]
    public async Task GivenAProviderThatThrowsOnServerError_WhenTheResultSuiteRuns_ThenTheCheckFailsNamingCoreBr01()
    {
        // Given: the result suite, derived over a fixture whose provider throws on a 5xx
        var suite = new BillingResultConformanceOver<ThrowsOnServerErrorFixture>();

        // When: the server-error check runs
        var failure = await Record.ExceptionAsync(suite.ServerErrorIsUnavailable);

        // Then: it fails, and says which rule was broken and by which operation
        Assert.IsType<FailException>(failure);
        Assert.Contains("Core BR-01", failure.Message);
        Assert.Contains("CreateCheckout", failure.Message);
    }

    public static TheoryData<string, string, Func<Task>> RuleBreakingProviders => new()
    {
        // AF-01: an operation throws
        { "Core BR-01", "CreateCheckout to answer a billing result when the stub answers a server error, but it threw HttpRequestException", () => Over<ThrowsOnServerErrorFixture>().ServerErrorIsUnavailable() },
        { "Core BR-01", "CreateCheckout to answer a billing result when the stub answers a server error, but it threw HttpRequestException", () => Over<ThrowsOnServerErrorFixture>().NoOperationThrowsForAnyStubAnswer() },
        { "Core BR-01", "CreateCheckout to answer a billing result when the stub answers something that is not what was asked, but it threw FormatException", () => Over<ThrowsOnUnexpectedAnswerFixture>().AnAnswerThatIsNotWhatWasAskedIsUnavailable() },
        { "Core BR-01", "CreatePortalSession to answer a billing result when the stub times out, but it threw TaskCanceledException", () => Over<PortalThrowsOnTimeoutFixture>().TimeoutIsUnavailable() },
        { "Core BR-01", "CreatePortalSession to answer a billing result when the stub times out, but it threw TaskCanceledException", () => Over<PortalThrowsOnTimeoutFixture>().NoOperationThrowsForAnyStubAnswer() },

        // FR-RS-01: Ok with the operation's value
        { "Core BR-01", "CreateCheckout to answer Ok with a checkout session when the stub answers Ok, but it answered Ok with no value", () => Over<OkWithoutValueFixture>().EveryOperationAnswersOkWithItsValue() },
        { "Core BR-01", "ChangePlan to answer Ok with true when the stub answers Ok, but it answered Ok with false", () => Over<AnswersFalseToChangesFixture>().EveryOperationAnswersOkWithItsValue() },
        { "Core BR-01", "GetSubscriptionState to answer Ok with Canceled or NotCanceled when the stub answers Ok, but it answered Ok with 7", () => Over<AnswersAnUndefinedSubscriptionStateFixture>().EveryOperationAnswersOkWithItsValue() },
        { "Core BR-01", "CreateCheckout to answer Ok with a checkout session when the stub answers Ok, but it answered Unavailable", () => Over<OkAsUnavailableFixture>().EveryOperationAnswersOkWithItsValue() },

        // AF-02: a client error without the stub's code
        { "Core BR-02", "when the stub answers a client error with it, but it answered Rejected with no error code", () => Over<RejectsWithoutCodeFixture>().ClientErrorIsRejectedWithTheStubsCode() },
        { "Core BR-02", "when the stub answers a client error with it, but it answered Rejected with fake_other_code", () => Over<RejectsWithAnotherCodeFixture>().ClientErrorIsRejectedWithTheStubsCode() },
        { "Core BR-02", "CreateCheckout to answer Rejected with kit_refused_", () => Over<ClientErrorAsUnavailableFixture>().ClientErrorIsRejectedWithTheStubsCode() },
        { "Core BR-02", "but it answered Unavailable", () => Over<ClientErrorAsUnavailableFixture>().ClientErrorIsRejectedWithTheStubsCode() },

        // AF-03: a failure that is not Unavailable
        { "Core BR-03", "CreateCheckout to answer Unavailable when the stub answers a server error, but it answered Rejected with fake_server_error", () => Over<ServerErrorAsRejectedFixture>().ServerErrorIsUnavailable() },
        { "Core BR-03", "CreateCheckout to answer Unavailable when the stub times out, but it answered Rejected with fake_timeout", () => Over<TimeoutAsRejectedFixture>().TimeoutIsUnavailable() },
        { "Core BR-03", "CreateCheckout to answer Unavailable when the stub fails at the network, but it answered Rejected with fake_unreachable", () => Over<NetworkFailureAsRejectedFixture>().NetworkFailureIsUnavailable() },
        { "Core BR-03", "CreateCheckout to answer Unavailable when the stub answers something that is not what was asked, but it answered Ok with a CheckoutSession", () => Over<UnexpectedAnswerAsOkFixture>().AnAnswerThatIsNotWhatWasAskedIsUnavailable() },

        // AF-04: idempotency keys
        { "Core BR-47", "CreateCheckout with an empty idempotency key to be Rejected with billing.idempotency_key_missing, but it answered Ok with a CheckoutSession", () => Over<SkipsKeyValidationFixture>().MissingAndOverLongIdempotencyKeysAreRejectedBeforeAnyStubCall() },
        { "Core BR-47", "CreateCheckout with an empty idempotency key to be Rejected with billing.idempotency_key_missing", () => Over<TakesNoKeysAndChecksNoneFixture>().MissingAndOverLongIdempotencyKeysAreRejectedBeforeAnyStubCall() },
        { "Core BR-47", "CreateCheckout with an idempotency key of 256 characters to be Rejected with billing.idempotency_key_too_long, but it answered Ok with a CheckoutSession", () => Over<AcceptsA256CharacterKeyFixture>().MissingAndOverLongIdempotencyKeysAreRejectedBeforeAnyStubCall() },
        { "Core BR-47", "CreateCheckout with an empty idempotency key to reach no stub call, but the stub received CreateCheckout", () => Over<CallsBeforeValidatingKeysFixture>().MissingAndOverLongIdempotencyKeysAreRejectedBeforeAnyStubCall() },
        { "Core BR-47", "to reach the stub unchanged, but the stub saw kit_key_", () => Over<RewritesIdempotencyKeysFixture>().IdempotencyKeysReachTheStubUnchanged() },
        { "Core BR-47", "-rewritten", () => Over<RewritesIdempotencyKeysFixture>().IdempotencyKeysReachTheStubUnchanged() },
        { "Core BR-47", "CreateCheckout's idempotency key kit_key_", () => Over<SendsNoKeysFixture>().IdempotencyKeysReachTheStubUnchanged() },
        { "Core BR-47", "to reach the stub unchanged, but the stub saw no key", () => Over<SendsNoKeysFixture>().IdempotencyKeysReachTheStubUnchanged() },
        { "Core BR-47", "to reach the stub unchanged, but the stub received no ChangeQuantity call", () => Over<AnswersQuantityChangesLocallyFixture>().IdempotencyKeysReachTheStubUnchanged() },
        { "Core BR-47", "CancelCheckout's idempotency key kit_key_", () => Over<UndeclaredCannotCancelFixture>().IdempotencyKeysReachTheStubUnchanged() },

        // AF-05: the read of a subscription answers anything but Unavailable to a client error
        { "Core BR-13", "GetSubscriptionState to answer Unavailable when the stub answers a client error", () => Over<RejectsUnreadableSubscriptionFixture>().AClientErrorReadingASubscriptionIsUnavailable() },
        { "Core BR-13", "but it answered Rejected with kit_refused_", () => Over<RejectsUnreadableSubscriptionFixture>().AClientErrorReadingASubscriptionIsUnavailable() },
        { "Core BR-13", "GetSubscriptionState to answer Unavailable when the stub answers a client error", () => Over<ReadsRefusedSubscriptionAsOkFixture>().AClientErrorReadingASubscriptionIsUnavailable() },
        { "Core BR-13", "but it answered Ok with NotCanceled", () => Over<ReadsRefusedSubscriptionAsOkFixture>().AClientErrorReadingASubscriptionIsUnavailable() },

        // UC-01 AF-03: a catalog code the settings do not map
        { "FR-PL-08", "'kit-plan'", () => Over<UnmappedPlanFixture>().EveryOperationAnswersOkWithItsValue() },
        { "FR-PL-08", "'kit-plan'", () => Over<UnmappedPlanFixture>().ClientErrorIsRejectedWithTheStubsCode() },
        { "FR-PL-08", "'kit-plan'", () => Over<UnmappedPlanFixture>().IdempotencyKeysReachTheStubUnchanged() }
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
        // A refusal of the subscription read answered Rejected breaks core BR-13, not core BR-02
        { "the client-error check of the other operations", () => Over<RejectsUnreadableSubscriptionFixture>().ClientErrorIsRejectedWithTheStubsCode() },
        // A client error answered without its code breaks core BR-02, not core BR-13
        { "the client-error check of the subscription read", () => Over<RejectsWithoutCodeFixture>().AClientErrorReadingASubscriptionIsUnavailable() },
        { "the client-error check of the subscription read", () => Over<ClientErrorAsUnavailableFixture>().AClientErrorReadingASubscriptionIsUnavailable() },
        // Each failure has its own check
        { "the timeout check", () => Over<ServerErrorAsRejectedFixture>().TimeoutIsUnavailable() },
        { "the network check", () => Over<TimeoutAsRejectedFixture>().NetworkFailureIsUnavailable() },
        { "the unexpected-answer check", () => Over<NetworkFailureAsRejectedFixture>().AnAnswerThatIsNotWhatWasAskedIsUnavailable() },
        { "the server-error check", () => Over<UnexpectedAnswerAsOkFixture>().ServerErrorIsUnavailable() },
        { "the server-error check", () => Over<PortalThrowsOnTimeoutFixture>().ServerErrorIsUnavailable() },
        // A key is refused before the catalog is looked at, so an unmapped plan does not fail the key refusals
        { "the key refusal check", () => Over<UnmappedPlanFixture>().MissingAndOverLongIdempotencyKeysAreRejectedBeforeAnyStubCall() },
        // A key rewritten on its way is still refused when missing or over-long
        { "the key refusal check", () => Over<RewritesIdempotencyKeysFixture>().MissingAndOverLongIdempotencyKeysAreRejectedBeforeAnyStubCall() }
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
        ["the conforming provider"] = typeof(BillingResultConformanceOver<FakeFixture>),
        ["a second configuration"] = typeof(BillingResultConformanceOver<SecondConfigurationFixture>),
        ["a provider declared to take no idempotency key"] = typeof(BillingResultConformanceOver<TakesNoKeysFixture>),
        ["a provider declared unable to cancel a checkout"] =
            typeof(BillingResultConformanceOver<CannotCancelCheckoutFixture>)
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
    public void GivenTheResultSuite_WhenItsChecksAreListed_ThenThereIsOneForEachRequirementAndTheSubscriptionRead()
    {
        // When / Then: FR-RS-01 to FR-RS-09, FR-RS-02 in two checks
        Assert.Equal(
        [
            "AClientErrorReadingASubscriptionIsUnavailable",
            "AnAnswerThatIsNotWhatWasAskedIsUnavailable",
            "ClientErrorIsRejectedWithTheStubsCode",
            "EveryOperationAnswersOkWithItsValue",
            "IdempotencyKeysReachTheStubUnchanged",
            "MissingAndOverLongIdempotencyKeysAreRejectedBeforeAnyStubCall",
            "NetworkFailureIsUnavailable",
            "NoOperationThrowsForAnyStubAnswer",
            "ServerErrorIsUnavailable",
            "TimeoutIsUnavailable"
        ], Checks);
    }

    private static List<string> Checks => typeof(BillingResultConformance<FakeFixture>).GetMethods()
        .Where(method => method.GetCustomAttributes(typeof(FactAttribute), true).Length > 0)
        .Select(method => method.Name).Order(StringComparer.Ordinal).ToList();

    private static BillingResultConformanceOver<TFixture> Over<TFixture>()
        where TFixture : IBillingProviderFixture, new() => new();
}
