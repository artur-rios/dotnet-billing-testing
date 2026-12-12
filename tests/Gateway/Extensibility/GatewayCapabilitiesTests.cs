using ArturRios.Billing.Gateway;

namespace ArturRios.Billing.Testing.Tests.Gateway.Extensibility;

[Trait("Category", "Unit")]
public class GatewayCapabilitiesTests
{
    private static GatewayCapabilities Valid() => new()
    {
        Company = "stripe",
        Currencies = new HashSet<string> { "BRL", "USD" },
        MethodInterfaces = new HashSet<GatewayMethodInterfaces> { GatewayMethodInterfaces.Card },
        PassesIdempotencyKeys = true,
        NotificationTolerance = TimeSpan.FromMinutes(5),
        NotificationKinds =
        [
            new("payment_intent.succeeded", GatewayEventTypes.PaymentSucceeded),
            new("charge.refunded", GatewayEventTypes.RefundSucceeded)
        ],
        UnmappedKind = "customer.created"
    };

    [Fact]
    public void GivenAValidDeclaration_WhenItIsValidated_ThenItHasNoFault()
    {
        // When / Then
        Assert.Empty(Valid().Validate());
    }

    [Fact]
    public void GivenADeclarationSilentOnCardEntry_WhenItIsRead_ThenCardEntryCallsTheCompany()
    {
        // When
        var capabilities = Valid();

        // Then
        Assert.False(capabilities.PreparesCardEntryLocally);
    }

    [Fact]
    public void GivenNoCurrency_WhenItIsValidated_ThenTheFaultSaysSo()
    {
        // Given
        var capabilities = Valid() with { Currencies = new HashSet<string>() };

        // When / Then
        Assert.Contains("declares no currency", Assert.Single(capabilities.Validate()));
    }

    [Fact]
    public void GivenNoMethodInterface_WhenItIsValidated_ThenTheFaultSaysSo()
    {
        // Given
        var capabilities = Valid() with { MethodInterfaces = new HashSet<GatewayMethodInterfaces>() };

        // When / Then
        Assert.Contains("declares no method interface", Assert.Single(capabilities.Validate()));
    }

    [Fact]
    public void GivenANotificationKindListedTwice_WhenItIsValidated_ThenTheFaultNamesTheKind()
    {
        // Given
        var capabilities = Valid() with
        {
            NotificationKinds =
            [
                new("charge.refunded", GatewayEventTypes.RefundSucceeded),
                new("charge.refunded", GatewayEventTypes.RefundFailed)
            ]
        };

        // When / Then
        Assert.Contains("notification kind 'charge.refunded' twice", Assert.Single(capabilities.Validate()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-30)]
    public void GivenAToleranceNotAboveZero_WhenItIsValidated_ThenTheFaultSaysSo(int seconds)
    {
        // Given
        var capabilities = Valid() with { NotificationTolerance = TimeSpan.FromSeconds(seconds) };

        // When
        var fault = Assert.Single(capabilities.Validate());

        // Then
        Assert.Contains("notification tolerance", fault);
        Assert.Contains("not greater than zero", fault);
    }

    [Fact]
    public void GivenNullSetsAndLists_WhenItIsValidated_ThenTheyCountAsEmpty()
    {
        // Given
        var capabilities = Valid() with { Currencies = null!, MethodInterfaces = null!, NotificationKinds = null! };

        // When
        var faults = capabilities.Validate();

        // Then
        Assert.Equal(2, faults.Count);
    }

    [Fact]
    public void GivenEveryFault_WhenItIsValidated_ThenEachIsReported()
    {
        // Given
        var capabilities = Valid() with
        {
            Currencies = new HashSet<string>(),
            MethodInterfaces = new HashSet<GatewayMethodInterfaces>(),
            NotificationKinds = [new("a", GatewayEventTypes.PaymentFailed), new("a", GatewayEventTypes.PaymentFailed)],
            NotificationTolerance = TimeSpan.Zero
        };

        // When / Then
        Assert.Equal(4, capabilities.Validate().Count);
    }

    [Fact]
    public void GivenTheMethodInterfaces_WhenTheirTypesAreRead_ThenEachNamesTheContractsInterface()
    {
        // When / Then
        Assert.Equal(typeof(ICardGateway), GatewayMethodInterfaces.Card.InterfaceType());
        Assert.Equal(typeof(IPixGateway), GatewayMethodInterfaces.Pix.InterfaceType());
        Assert.Throws<ArgumentOutOfRangeException>(() => ((GatewayMethodInterfaces)99).InterfaceType());
    }
}
