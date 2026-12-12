namespace ArturRios.Billing.Testing.Tests.Extensibility;

[Trait("Category", "Unit")]
public class ProviderCapabilitiesTests
{
    private static ProviderCapabilities Valid() => new()
    {
        Styles = new HashSet<CheckoutStyles> { CheckoutStyles.Hosted },
        CanCancelCheckout = true,
        SubscriptionStatuses =
        [
            new("active", SubscriptionStates.Active),
            new("canceled", SubscriptionStates.Canceled)
        ],
        CheckoutStatuses = [new("open", CheckoutStates.Open), new("complete", CheckoutStates.Paid)],
        WebhookTolerance = TimeSpan.FromMinutes(5),
        Currencies = ["BRL", "USD"],
        TakesIdempotencyKeys = true
    };

    [Fact]
    public void GivenAValidDeclaration_WhenItIsValidated_ThenItHasNoFault()
    {
        // Given / When
        var faults = Valid().Validate();

        // Then
        Assert.Empty(faults);
    }

    [Fact]
    public void GivenADeclarationWithNoCheckoutStyle_WhenItIsValidated_ThenTheFaultSaysSo()
    {
        // Given
        var capabilities = Valid() with { Styles = new HashSet<CheckoutStyles>() };

        // When
        var fault = Assert.Single(capabilities.Validate());

        // Then
        Assert.Contains("declares no checkout style", fault);
    }

    [Fact]
    public void GivenADeclarationWithNullStyles_WhenItIsValidated_ThenItCountsAsNoCheckoutStyle()
    {
        // Given
        var capabilities = Valid() with { Styles = null! };

        // When / Then
        Assert.Contains("declares no checkout style", Assert.Single(capabilities.Validate()));
    }

    [Fact]
    public void GivenASubscriptionStatusListedTwice_WhenItIsValidated_ThenTheFaultNamesTheStatus()
    {
        // Given
        var capabilities = Valid() with
        {
            SubscriptionStatuses =
            [
                new("active", SubscriptionStates.Active),
                new("active", SubscriptionStates.Trialing)
            ]
        };

        // When
        var fault = Assert.Single(capabilities.Validate());

        // Then
        Assert.Contains("subscription status 'active' twice", fault);
    }

    [Fact]
    public void GivenACheckoutStatusListedTwice_WhenItIsValidated_ThenTheFaultNamesTheStatus()
    {
        // Given
        var capabilities = Valid() with
        {
            CheckoutStatuses = [new("open", CheckoutStates.Open), new("open", CheckoutStates.Open)]
        };

        // When
        var fault = Assert.Single(capabilities.Validate());

        // Then
        Assert.Contains("checkout status 'open' twice", fault);
    }

    [Fact]
    public void GivenStatusesThatDifferOnlyInCase_WhenItIsValidated_ThenTheyAreDifferentStatuses()
    {
        // Given: a provider's raw statuses are wire values, compared exactly
        var capabilities = Valid() with
        {
            CheckoutStatuses = [new("open", CheckoutStates.Open), new("OPEN", CheckoutStates.Open)]
        };

        // When / Then
        Assert.Empty(capabilities.Validate());
    }

    [Fact]
    public void GivenASubscriptionStatusMappedToUnknown_WhenItIsValidated_ThenTheFaultNamesTheStatus()
    {
        // Given
        var capabilities = Valid() with
        {
            SubscriptionStatuses = [new("mystery", SubscriptionStates.Unknown)]
        };

        // When
        var fault = Assert.Single(capabilities.Validate());

        // Then
        Assert.Contains("'mystery'", fault);
        Assert.Contains("Unknown", fault);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void GivenAToleranceThatIsNotGreaterThanZero_WhenItIsValidated_ThenTheFaultSaysSo(int seconds)
    {
        // Given
        var capabilities = Valid() with { WebhookTolerance = TimeSpan.FromSeconds(seconds) };

        // When
        var fault = Assert.Single(capabilities.Validate());

        // Then
        Assert.Contains("webhook tolerance", fault);
        Assert.Contains("not greater than zero", fault);
    }

    [Fact]
    public void GivenAToleranceOfOneTick_WhenItIsValidated_ThenItIsAccepted()
    {
        // Given
        var capabilities = Valid() with { WebhookTolerance = TimeSpan.FromTicks(1) };

        // When / Then
        Assert.Empty(capabilities.Validate());
    }

    [Fact]
    public void GivenSeveralFaults_WhenItIsValidated_ThenEveryFaultIsReported()
    {
        // Given
        var capabilities = Valid() with
        {
            Styles = new HashSet<CheckoutStyles>(),
            CheckoutStatuses = [new("open", CheckoutStates.Open), new("open", CheckoutStates.Expired)],
            WebhookTolerance = TimeSpan.Zero
        };

        // When
        var faults = capabilities.Validate();

        // Then
        Assert.Equal(3, faults.Count);
    }

    [Fact]
    public void GivenNullStatusLists_WhenItIsValidated_ThenTheyCountAsNoStatusesAndAreNoFault()
    {
        // Given
        var capabilities = Valid() with { SubscriptionStatuses = null!, CheckoutStatuses = null! };

        // When / Then
        Assert.Empty(capabilities.Validate());
    }
}
