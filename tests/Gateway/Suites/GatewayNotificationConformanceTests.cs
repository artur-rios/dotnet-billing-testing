using ArturRios.Billing.Testing.Tests.Gateway.Fakes;
using Xunit.Sdk;

namespace ArturRios.Billing.Testing.Tests.Gateway.Suites;

/// <summary>The notification suite over any fixture; internal, so xUnit does not discover it.</summary>
internal sealed class GatewayNotificationConformanceOver<TFixture> : GatewayNotificationConformance<TFixture>
    where TFixture : IPaymentGatewayFixture, new();

/// <summary>The fake gateway passes every notification check.</summary>
public sealed class FakeGatewayNotificationConformance : GatewayNotificationConformance<FakeGatewayFixture>;

[Trait("Category", "Unit")]
public class GatewayNotificationConformanceTests
{
    public static TheoryData<string, string, Func<Task>> RuleBreakingGateways => new()
    {
        { "Core BR-39", "Accepted as RefundSucceeded", () => Over<WrongTypeFixture>().EveryDeclaredKindIsAcceptedAsItsType() },
        { "Core BR-40", "with the company's event id", () => Over<NewEventIdsFixture>().EveryDeclaredKindIsAcceptedAsItsType() },
        { "Core BR-46", "the reference kit_reference_", () => Over<DropsReferenceFixture>().EveryDeclaredKindIsAcceptedAsItsType() },
        { "Core BR-39", "signed 301 seconds before now to be Refused", () => Over<WideToleranceFixture>().NotificationsAreReadOnlyWithinTheTolerance() },
        { "Core BR-39", "with a signature for another body to be Refused", () => Over<IgnoresSignatureFixture>().BadlySignedNotificationsAreRefused() },
        { "Core BR-39", "Refused", () => Over<IgnoresGarbageFixture>().UnreadableVerifiedBodiesAreRefused() },
        { "Core BR-39", "Ignored", () => Over<RefusesUnmappedFixture>().TheUnmappedKindIsIgnored() },
        { "Core BR-39", "in upper case", () => Over<CaseSensitiveHeadersFixture>().HeaderNamesMatchInAnyCase() },
        { "Core BR-40", "the same event id", () => Over<NewEventIdsFixture>().ReadingTwiceGivesTheSameEventId() },
        { "Core BR-39", "threw JsonException", () => Over<ThrowsOnGarbageFixture>().ReadingNeverThrowsNorCallsTheCompany() },
        { "Core BR-39", "the stub received CheckCredentials", () => Over<CallsStubOnReadFixture>().ReadingNeverThrowsNorCallsTheCompany() },
        { "Core BR-46", "the dispute's id", () => Over<SwapsDisputeIdFixture>().DisputeAndCardSavingEventsNameTheirObjects() },
        { "Core BR-46", "ended Lost", () => Over<FlipsDisputeOutcomeFixture>().DisputeAndCardSavingEventsNameTheirObjects() },
        { "Core BR-46", "naming the confirmation", () => Over<MisnamesConfirmationFixture>().DisputeAndCardSavingEventsNameTheirObjects() }
    };

    [Theory]
    [MemberData(nameof(RuleBreakingGateways))]
    public async Task GivenAGatewayBreakingANotificationRule_WhenItsCheckRuns_ThenTheCheckFailsNamingTheRule(
        string rule, string fault, Func<Task> check)
    {
        // When
        var failure = await Record.ExceptionAsync(check);

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Contains(rule, failure.Message);
        Assert.Contains(fault, failure.Message);
    }

    [Fact]
    public async Task GivenAGatewayDeclaredToVerifyByReadingBack_WhenReadingCallsTheStub_ThenTheCheckPasses()
    {
        // When
        var failure = await Record.ExceptionAsync(
            Over<ReadsBackFixture>().ReadingNeverThrowsNorCallsTheCompany);

        // Then
        Assert.Null(failure);
    }

    [Fact]
    public async Task GivenAGatewayDeclaringNoDisputeOrCardSavingKind_WhenThatCheckRuns_ThenItPasses()
    {
        // When
        var failure = await Record.ExceptionAsync(
            Over<FewKindsFixture>().DisputeAndCardSavingEventsNameTheirObjects);

        // Then
        Assert.Null(failure);
    }

    private static GatewayNotificationConformanceOver<TFixture> Over<TFixture>()
        where TFixture : IPaymentGatewayFixture, new() => new();
}
