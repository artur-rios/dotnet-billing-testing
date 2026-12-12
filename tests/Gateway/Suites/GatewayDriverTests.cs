using ArturRios.Billing.Gateway;
using ArturRios.Billing.Testing.Tests.Gateway.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace ArturRios.Billing.Testing.Tests.Gateway.Suites;

[Trait("Category", "Unit")]
public class GatewayDriverTests
{
    private static readonly GatewayPayment Payment = new()
    {
        PaymentId = "pay_1",
        Amount = new Money(1990, "BRL"),
        State = GatewayPaymentStates.Succeeded
    };

    private static readonly SavedMethod Method = new()
    {
        Token = "pm_1",
        CustomerToken = "cus_1",
        Brand = "visa",
        Last4 = "4242",
        ExpiryMonth = 1,
        ExpiryYear = 2031,
        IssuerCountry = "BR"
    };

    private static readonly (CardEntryModes Mode, GatewayAnswer Answer, string? Fault)[] ModeCases =
    [
        (CardEntryModes.Pay, Answer(GatewayResult<CardConfirmation>.Declined("card_declined")), "it answered Declined with card_declined"),
        (CardEntryModes.Pay, Complete(CardEntryModes.Save, null, Method), "it carries no payment"),
        (CardEntryModes.Save, Complete(CardEntryModes.Pay, Payment, null), "it carries a payment"),
        (CardEntryModes.PayAndSave, Complete(CardEntryModes.Pay, Payment, null), "it carries no saved method"),
        (CardEntryModes.Pay, Complete(CardEntryModes.PayAndSave, Payment, Method), "it carries a saved method"),
        (CardEntryModes.Save, Complete(CardEntryModes.Save, null, Method with { IssuerCountry = null }), "its saved method has no issuing country"),
        (CardEntryModes.Save, Complete(CardEntryModes.Save, null, Method), null)
    ];

    public static TheoryData<int> ModeCaseNumbers => [.. Enumerable.Range(0, ModeCases.Length)];

    public static TheoryData<int> AnswerCaseNumbers => [.. Enumerable.Range(0, AnswerCases.Length)];

    [Theory]
    [MemberData(nameof(ModeCaseNumbers))]
    public void GivenAConfirmationAnswer_WhenItIsCheckedAgainstAMode_ThenItsFaultIsNamed(int number)
    {
        // Given
        var (mode, answer, fault) = ModeCases[number];

        // When
        var named = GatewayDriver.ModeFault(mode, answer);

        // Then
        Assert.Equal(fault, named);
    }

    private static readonly (GatewayAnswer Answer, string Text)[] AnswerCases =
    [
        (Answer(GatewayResult<bool>.Succeeded(true)), "Succeeded with True"),
        (Answer(GatewayResult<GatewayPayment?>.Succeeded(null)), "Succeeded with no value"),
        (Answer(GatewayResult<bool>.Declined("card_declined")), "Declined with card_declined"),
        (Answer(GatewayResult<GatewayPayment>.NeedsCustomer("https://bank.invalid/3ds")), "NeedsCustomer with a customer action and no value"),
        (new GatewayAnswer(GatewayOutcomes.NeedsCustomer, null, null, "", false), "NeedsCustomer with no customer action and no value"),
        (Answer(GatewayResult<bool>.Unavailable(outcomeUnknown: false)), "Unavailable with OutcomeUnknown false"),
        (Answer(GatewayResult<bool>.Unavailable()), "Unavailable with OutcomeUnknown true")
    ];

    [Theory]
    [MemberData(nameof(AnswerCaseNumbers))]
    public void GivenAnAnswer_WhenItIsReported_ThenItReadsAsItsOutcome(int number)
    {
        // Given
        var (answer, text) = AnswerCases[number];

        // When
        var reported = answer.ToString();

        // Then
        Assert.Equal(text, reported);
    }

    [Fact]
    public async Task GivenAnOperationTheStubDoesNotServe_WhenItIsRun_ThenTheDriverRefusesIt()
    {
        // Given
        var fixture = new FakeGatewayFixture();
        await using var services = new ServiceCollection().BuildServiceProvider();
        var driver = new GatewayDriver(new GatewayCheckContext(fixture, fixture.Fake,
            new FixedClock(GatewayConformanceSuite<FakeGatewayFixture>.KitNow), new LogCapture(), "KIT_ABCDEF12",
            new Dictionary<string, string>(), services));

        // When
        var failure = await Record.ExceptionAsync(() =>
            driver.RunAsync(GatewayOperations.ReadNotification, GatewayStubAnswer.Succeeded()));

        // Then
        Assert.IsType<System.Diagnostics.UnreachableException>(failure);
    }

    private static GatewayAnswer Answer<T>(GatewayResult<T> result) => GatewayAnswer.Of(result);

    private static GatewayAnswer Complete(CardEntryModes mode, GatewayPayment? payment, SavedMethod? method) =>
        Answer(GatewayResult<CardConfirmation>.Succeeded(CardConfirmation.Complete("cc_1", mode, payment, method)));
}
