using ArturRios.Billing.Gateway;

namespace ArturRios.Billing.Testing.Tests.Gateway.Fake;

[Trait("Category", "Unit")]
public class FakePaymentGatewayFactoryTests
{
    [Fact]
    public void GivenAFactory_WhenItsFieldsAreRead_ThenItNamesItsCompanyAndItsOneAccountField()
    {
        // When
        var factory = new FakePaymentGatewayFactory("stripe-fake");

        // Then
        Assert.Equal("stripe-fake", factory.Company);
        var field = Assert.Single(factory.CredentialFields);
        Assert.Equal("account", field.Name);
        Assert.False(field.IsSecret);
    }

    [Fact]
    public void GivenTheSameAccount_WhenTwoGatewaysAreCreated_ThenTheyAreTheSameFake()
    {
        // Given
        var factory = new FakePaymentGatewayFactory();

        // When
        var first = factory.Create(new Dictionary<string, string> { ["account"] = "acct_1" });
        var second = factory.Create(new Dictionary<string, string> { ["account"] = "acct_1" });
        var other = factory.Create(new Dictionary<string, string> { ["account"] = "acct_2" });

        // Then
        Assert.Same(first.Value, second.Value);
        Assert.NotSame(first.Value, other.Value);
        var fake = Assert.IsType<FakePaymentGateway>(first.Value);
        Assert.Equal("fake", fake.Company);
        Assert.True(fake.Currencies.SetEquals(["BRL", "USD"]));
    }

    [Fact]
    public void GivenCurrencies_WhenAGatewayIsCreated_ThenItChargesInThem()
    {
        // When
        var created = new FakePaymentGatewayFactory("pix-only", ["BRL"])
            .Create(new Dictionary<string, string> { ["account"] = "acct_1" });

        // Then
        Assert.True(created.Value!.Currencies.SetEquals(["BRL"]));
        Assert.Equal("pix-only", created.Value.Company);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void GivenAMissingOrEmptyAccount_WhenAGatewayIsCreated_ThenItIsDeclinedNamingTheField(string? account)
    {
        // Given
        var credentials = account is null
            ? new Dictionary<string, string>()
            : new Dictionary<string, string> { ["account"] = account };

        // When
        var created = new FakePaymentGatewayFactory().Create(credentials);

        // Then
        Assert.Equal(GatewayOutcomes.Declined, created.Outcome);
        Assert.Equal(GatewayErrorCodes.CredentialsInvalid, created.Code);
        Assert.Contains("account", created.Message);
    }

    [Fact]
    public void GivenNoCredentials_WhenAGatewayIsCreated_ThenItThrows()
    {
        // When / Then
        Assert.Throws<ArgumentNullException>(() => new FakePaymentGatewayFactory().Create(null!));
    }
}
