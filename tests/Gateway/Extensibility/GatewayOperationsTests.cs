namespace ArturRios.Billing.Testing.Tests.Gateway.Extensibility;

[Trait("Category", "Unit")]
public class GatewayOperationsTests
{
    [Fact]
    public void GivenTheGatewayOperations_WhenTheyAreListed_ThenTheyAreExactlyTheSpecifiedValues()
    {
        // When
        var operations = Enum.GetNames<GatewayOperations>();

        // Then
        Assert.Equal(
        [
            "CheckCredentials", "PrepareCardEntry", "ConfirmCard", "GetCardConfirmation", "ChargeSavedMethod",
            "StartPixPayment", "Refund", "GetPayment", "FindPayment", "GetSavedMethod", "RemoveSavedMethod", "ReadNotification"
        ], operations);
    }
}
