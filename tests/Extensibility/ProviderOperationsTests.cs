namespace ArturRios.Billing.Testing.Tests.Extensibility;

[Trait("Category", "Unit")]
public class ProviderOperationsTests
{
    [Fact]
    public void GivenTheOperations_WhenTheyAreListed_ThenThereIsOnePerIBillingProviderCallThatReachesTheProvider()
    {
        // Given: every member of IBillingProvider but Name and ReadWebhook, which never call the provider
        var calls = typeof(IBillingProvider).GetMethods()
            .Select(method => method.Name)
            .Where(name => name != nameof(IBillingProvider.ReadWebhook) && !name.StartsWith("get_"))
            .Select(name => name.Replace("Async", ""))
            .Order();

        // When
        var operations = Enum.GetNames<ProviderOperations>().Order();

        // Then
        Assert.Equal(calls, operations);
    }
}
