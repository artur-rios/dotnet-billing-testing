using ArturRios.Billing.Testing.Tests.Gateway.Fakes;
using Xunit.Sdk;

namespace ArturRios.Billing.Testing.Tests.Gateway.Suites;

/// <summary>The operation suite over any fixture; internal, so xUnit does not discover it.</summary>
internal sealed class PaymentGatewayConformanceOver<TFixture> : PaymentGatewayConformance<TFixture>
    where TFixture : IPaymentGatewayFixture, new();

/// <summary>The fake gateway, card and Pix, in BRL and USD, passes every operation check.</summary>
public sealed class FakeGatewayOperationConformance : PaymentGatewayConformance<FakeGatewayFixture>;

[Trait("Category", "Unit")]
public class PaymentGatewayConformanceTests
{
    public static TheoryData<string, string, Func<Task>> RuleBreakingGateways => new()
    {
        { "Core BR-30", "threw HttpRequestException", () => Over<ThrowsOnFailureFixture>().NoOperationThrowsForAnyStubAnswer() },
        { "Core BR-30", "to answer Succeeded", () => Over<SuccessWithoutValueFixture>().EveryOperationAnswersSucceededWhenTheStubSucceeds() },
        { "Core BR-31", "Declined with kit_declined", () => Over<DeclinedAsUnavailableFixture>().EveryOperationAnswersDeclinedWithTheStubsCode() },
        { "Core BR-32", "to answer Unavailable", () => Over<FailureAsDeclinedFixture>().EveryOperationAnswersUnavailableWhenTheCompanyFails() },
        { "Core BR-33", "to answer NeedsCustomer", () => Over<NeedsCustomerAsUnavailableFixture>().CardStepsAnswerNeedsCustomerWithAnAction() },
        { "Core BR-35", "issuing country", () => Over<MethodWithoutCountryFixture>().ConfirmedCardsAnswerWhatTheirModeAsked() },
        { "Core BR-37", "no charge to reach the stub", () => Over<ChargesBrazilianCardsFixture>().BrazilianCardsAreChargedInBrlOnly() },
        { "to reach no stub call", "the stub received", () => Over<CallsBeforeValidatingFixture>().RefusedRequestsNeverReachTheStub() },
        { "Core BR-34", "-rewritten", () => Over<RewritesKeysFixture>().IdempotencyKeysReachTheStubUnchanged() },
        { "Core BR-30", "Succeeded with false", () => Over<RemovesAnythingFixture>().RemovingASavedMethodSaysWhetherItWasThere() },
        { "Core BR-30", "the method it was asked for", () => Over<ReadsAnotherMethodFixture>().SavedMethodsAreReadBackByToken() },
        { "Core BR-30", "does not know to answer Declined", () => Over<UnknownIdsUnavailableFixture>().SavedMethodsAreReadBackByToken() },
        { "Core BR-31", "kit_credentials_refused", () => Over<AcceptsAnyCredentialsFixture>().CredentialsAreCheckedAtTheCompany() },
        { "Core BR-38", "the expiry it asked for", () => Over<ShiftsPixExpiryFixture>().PixChargesCarryAPayloadAndTheirExpiry() },
        { "Core BR-41", "to implement IPixGateway, as declared", () => Over<UndeclaredInterfaceFixture>().TheGatewayImplementsExactlyItsDeclaredInterfaces() },
        { "Core BR-41", "not to implement IPixGateway", () => Over<ExtraInterfaceFixture>().TheGatewayImplementsExactlyItsDeclaredInterfaces() },
        { "Core BR-44", "the setting FAKE_REGION is not", () => Over<SettingOutsidePrefixFixture>().SettingsAreReadUnderTheKitPrefix() },
        { "Core BR-44", "FAKE_REGION was read", () => Over<ReadsOutsidePrefixFixture>().SettingsAreReadUnderTheKitPrefix() },
        { "Core BR-44", "it succeeded", () => Over<DefaultsMissingSettingFixture>().SettingsAreReadUnderTheKitPrefix() },
        { "Core BR-44", "it shows the value of", () => Over<LeaksSettingValueFixture>().SettingsAreReadUnderTheKitPrefix() },
        { "Core BR-44", "no call to the stub", () => Over<CallsStubWhileRegisteringFixture>().SettingsAreReadUnderTheKitPrefix() },
        { "Core BR-35", "the reference kit_reference_", () => Over<LogsReferencesFixture>().LogLinesCarryNoSecretTheKitUsed() },
        { "Core BR-45", "it registered none", () => Over<NoFactoryFixture>().TheFactoryCreatesGatewaysFromCredentials() },
        { "Core BR-45", "it names other", () => Over<OtherCompanyFactoryFixture>().TheFactoryCreatesGatewaysFromCredentials() },
        { "Core BR-45", "to create a gateway from the fixture's credentials", () => Over<RefusingFactoryFixture>().TheFactoryCreatesGatewaysFromCredentials() },
        { "Core BR-45", "like the registered one", () => Over<DetachedFactoryFixture>().TheFactoryCreatesGatewaysFromCredentials() },
        { "Core BR-45", "with account left out", () => Over<LenientFactoryFixture>().TheFactoryCreatesGatewaysFromCredentials() },
        { "Core BR-45", "naming account", () => Over<NamelessFactoryFixture>().TheFactoryCreatesGatewaysFromCredentials() },
        { "Core BR-45", "shows a credential's value", () => Over<LeakyFactoryFixture>().TheFactoryCreatesGatewaysFromCredentials() },
        { "Core BR-45", "threw KeyNotFoundException", () => Over<ThrowingFactoryFixture>().TheFactoryCreatesGatewaysFromCredentials() },
        { "Core BR-32", "OutcomeUnknown true", () => Over<OutcomeKnownOnFailureFixture>().MoneyMovingFailuresLeaveTheOutcomeUnknown() },
        { "Core BR-33", "while its customer step is open", () => Over<ForgetsConfirmationsFixture>().PendingConfirmationsAreReadBackById() },
        { "Core BR-34", "to be found by it", () => Over<FindsNothingFixture>().PaymentsAreFoundByReference() },
        { "Core BR-34", "Succeeded with no payment", () => Over<UnknownReferencesUnavailableFixture>().PaymentsAreFoundByReference() },
        { "Core BR-33", "ChargeSavedMethod to answer NeedsCustomer", () => Over<ChargeStepWithoutPaymentFixture>().CardStepsAnswerNeedsCustomerWithAnAction() },
        { "Core BR-31", "to be Declined with billing.token_missing", () => Over<SkipsValidationFixture>().RefusedRequestsNeverReachTheStub() },
        { "Core BR-33", "does not know to read back Declined", () => Over<UnknownIdsUnavailableFixture>().PendingConfirmationsAreReadBackById() },
        { "Core BR-33", "the complete confirmation for PayAndSave", () => Over<MethodWithoutCountryFixture>().PendingConfirmationsAreReadBackById() },
        { "Core BR-33", "read back Declined with kit_authentication_failed", () => Over<DeclinedAsUnavailableFixture>().PendingConfirmationsAreReadBackById() },
        { "Core BR-37", "it answered Declined with card_declined", () => Over<MislabelsMismatchFixture>().BrazilianCardsAreChargedInBrlOnly() },
        { "Core BR-37", "in BRL to go through", () => Over<DeclinesBrlFixture>().BrazilianCardsAreChargedInBrlOnly() },
        { "Core BR-31", "Succeeded with true when the stub accepts them", () => Over<SuccessWithoutValueFixture>().CredentialsAreCheckedAtTheCompany() },
        { "Core BR-41", "to implement IPixGateway, as declared", () => Over<UndeclaredInterfaceFixture>().PixChargesCarryAPayloadAndTheirExpiry() },
        { "Core BR-41", "to implement ICardGateway, as declared", () => Over<MissingCardFixture>().ConfirmedCardsAnswerWhatTheirModeAsked() },
        { "Core BR-45", "with no call to the stub", () => Over<CallingFactoryFixture>().TheFactoryCreatesGatewaysFromCredentials() },
        { "Core BR-31", "PrepareCardEntry to answer Declined", () => Over<UndeclaredLocalCardEntryFixture>().EveryOperationAnswersDeclinedWithTheStubsCode() },
        { "Core BR-32", "PrepareCardEntry to answer Unavailable", () => Over<UndeclaredLocalCardEntryFixture>().EveryOperationAnswersUnavailableWhenTheCompanyFails() },
        { "Kit BR-24", "the stub received PrepareCardEntry", () => Over<CallingCardEntryFixture>().CardEntryPreparedLocallyNeverReachesTheStub() },
        { "Kit BR-24", "Company = another", () => Over<LocalCardEntryForAnotherCompanyFixture>().CardEntryPreparedLocallyNeverReachesTheStub() }
    };

    [Theory]
    [MemberData(nameof(RuleBreakingGateways))]
    public async Task GivenAGatewayBreakingARule_WhenItsCheckRuns_ThenTheCheckFailsNamingTheRule(string rule,
        string fault, Func<Task> check)
    {
        // When
        var failure = await Record.ExceptionAsync(check);

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Contains(rule, failure.Message);
        Assert.Contains(fault, failure.Message);
    }

    private static readonly Dictionary<string, Type> PartialGateways = new()
    {
        ["card only, in BRL, passing no key"] = typeof(PaymentGatewayConformanceOver<CardOnlyGatewayFixture>),
        ["Pix only"] = typeof(PaymentGatewayConformanceOver<PixOnlyGatewayFixture>),
        ["card entry prepared locally"] = typeof(PaymentGatewayConformanceOver<LocalCardEntryFixture>)
    };

    public static TheoryData<string, string> PartialGatewayChecks
    {
        get
        {
            var checks = typeof(PaymentGatewayConformance<FakeGatewayFixture>).GetMethods()
                .Where(method => method.GetCustomAttributes(typeof(FactAttribute), true).Length > 0)
                .Select(method => method.Name).Order(StringComparer.Ordinal).ToList();
            var data = new TheoryData<string, string>();
            foreach (var gateway in PartialGateways.Keys)
            {
                foreach (var check in checks)
                {
                    data.Add(gateway, check);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(PartialGatewayChecks))]
    public async Task GivenAGatewayDeclaringPartOfTheContract_WhenACheckRuns_ThenItPassesAsTheDeclarationAllows(
        string gateway, string check)
    {
        // Given
        var suiteType = PartialGateways[gateway];
        var suite = Activator.CreateInstance(suiteType)!;

        // When
        var failure = await Record.ExceptionAsync(() => (Task)suiteType.GetMethod(check)!.Invoke(suite, null)!);

        // Then
        Assert.Null(failure);
    }

    [Fact]
    public async Task GivenAFactoryWithASecretCredential_WhenTheLogCheckRuns_ThenItPassesWhenNoLineCarriesIt()
    {
        // When
        var failure = await Record.ExceptionAsync(Over<LeakyFactoryFixture>().LogLinesCarryNoSecretTheKitUsed);

        // Then
        Assert.Null(failure);
    }

    private static PaymentGatewayConformanceOver<TFixture> Over<TFixture>()
        where TFixture : IPaymentGatewayFixture, new() => new();
}
