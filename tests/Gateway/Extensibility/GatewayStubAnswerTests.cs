using ArturRios.Billing.Gateway;

namespace ArturRios.Billing.Testing.Tests.Gateway.Extensibility;

[Trait("Category", "Unit")]
public class GatewayStubAnswerTests
{
    public static TheoryData<GatewayStubAnswer, GatewayStubAnswerKinds> PlainAnswers => new()
    {
        { GatewayStubAnswer.NeedsCustomer(), GatewayStubAnswerKinds.NeedsCustomer },
        { GatewayStubAnswer.NotFound(), GatewayStubAnswerKinds.NotFound },
        { GatewayStubAnswer.ServerError(), GatewayStubAnswerKinds.ServerError },
        { GatewayStubAnswer.Timeout(), GatewayStubAnswerKinds.Timeout },
        { GatewayStubAnswer.NetworkFailure(), GatewayStubAnswerKinds.NetworkFailure },
        { GatewayStubAnswer.Undocumented(), GatewayStubAnswerKinds.Undocumented }
    };

    [Theory]
    [MemberData(nameof(PlainAnswers))]
    public void GivenAPlainAnswer_WhenItIsBuilt_ThenItHasItsKindAndNoCodeOrPaymentState(GatewayStubAnswer answer,
        GatewayStubAnswerKinds kind)
    {
        // Then
        Assert.Equal(kind, answer.Kind);
        Assert.Null(answer.Code);
        Assert.Null(answer.PaymentState);
    }

    [Fact]
    public void GivenNoPaymentState_WhenSucceededIsBuilt_ThenThePaymentSucceeded()
    {
        // When
        var answer = GatewayStubAnswer.Succeeded();

        // Then
        Assert.Equal(GatewayStubAnswerKinds.Succeeded, answer.Kind);
        Assert.Equal(GatewayPaymentStates.Succeeded, answer.PaymentState);
    }

    [Fact]
    public void GivenAPendingPayment_WhenSucceededIsBuilt_ThenThePaymentIsPending()
    {
        // When / Then
        Assert.Equal(GatewayPaymentStates.Pending, GatewayStubAnswer.Succeeded(GatewayPaymentStates.Pending).PaymentState);
    }

    [Theory]
    [InlineData(GatewayPaymentStates.Failed)]
    [InlineData(GatewayPaymentStates.NeedsCustomer)]
    [InlineData(GatewayPaymentStates.Canceled)]
    public void GivenAPaymentStateOtherThanPendingOrSucceeded_WhenSucceededIsBuilt_ThenItThrows(
        GatewayPaymentStates state)
    {
        // When / Then
        Assert.Throws<ArgumentOutOfRangeException>(() => GatewayStubAnswer.Succeeded(state));
    }

    [Fact]
    public void GivenACode_WhenDeclinedIsBuilt_ThenItCarriesTheCode()
    {
        // When
        var answer = GatewayStubAnswer.Declined("card_declined");

        // Then
        Assert.Equal(GatewayStubAnswerKinds.Declined, answer.Kind);
        Assert.Equal("card_declined", answer.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void GivenNoCode_WhenDeclinedIsBuilt_ThenItThrows(string? code)
    {
        // When / Then
        Assert.ThrowsAny<ArgumentException>(() => GatewayStubAnswer.Declined(code!));
    }
}
