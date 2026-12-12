using System.Collections.Concurrent;

namespace ArturRios.Billing.Testing.Tests.Suites;

[Trait("Category", "Unit")]
public class StubsOnlyGuardTests
{
    [Fact]
    public async Task GivenARequestWithAQuery_WhenTheGuardReceivesIt_ThenItIsRefusedAndRecordedWithoutTheQuery()
    {
        // Given
        var bypasses = new ConcurrentQueue<string>();
        using var invoker = new HttpMessageInvoker(new StubsOnlyGuard(bypasses));
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.real.example/v1/customers?email=x");

        // When
        var failure = await Record.ExceptionAsync(() =>
            invoker.SendAsync(request, TestContext.Current.CancellationToken));

        // Then
        Assert.Contains("Kit BR-20", Assert.IsType<HttpRequestException>(failure).Message);
        Assert.Equal("GET https://api.real.example/v1/customers", Assert.Single(bypasses));
    }

    [Fact]
    public async Task GivenARequestWithNoUri_WhenTheGuardReceivesIt_ThenItIsRefusedAndRecordedByItsMethod()
    {
        // Given
        var bypasses = new ConcurrentQueue<string>();
        using var invoker = new HttpMessageInvoker(new StubsOnlyGuard(bypasses));
        using var request = new HttpRequestMessage();

        // When
        var failure = await Record.ExceptionAsync(() =>
            invoker.SendAsync(request, TestContext.Current.CancellationToken));

        // Then
        Assert.IsType<HttpRequestException>(failure);
        Assert.Equal("GET ", Assert.Single(bypasses));
    }
}
