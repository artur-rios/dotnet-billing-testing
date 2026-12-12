using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ArturRios.Billing.Testing.Tests.Helpers;

[Trait("Category", "Unit")]
public class ProgrammableHttpHandlerTests
{
    private static readonly Uri BaseAddress = new("https://stub.invalid/");

    private static HttpClient ClientOver(ProgrammableHttpHandler handler) =>
        new(handler, disposeHandler: false) { BaseAddress = BaseAddress };

    [Fact]
    public async Task GivenAQueuedAnswer_WhenARequestMatchesItsMethodAndPath_ThenItIsAnsweredWithTheQueuedStatusAndBody()
    {
        // Given
        var handler = new ProgrammableHttpHandler();
        handler.Answer(HttpMethod.Post, "/v1/checkouts", HttpStatusCode.Created, """{"id":"cs_1"}""");
        using var client = ClientOver(handler);

        // When
        using var response = await client.PostAsync("v1/checkouts", new StringContent("{}"),
            TestContext.Current.CancellationToken);

        // Then
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("""{"id":"cs_1"}""", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task GivenAQueuedAnswerWithAMediaType_WhenItIsServed_ThenTheBodyCarriesThatMediaType()
    {
        // Given
        var handler = new ProgrammableHttpHandler();
        handler.Answer(HttpMethod.Get, "/status", HttpStatusCode.OK, "fine", "text/plain");
        using var client = ClientOver(handler);

        // When
        using var response = await client.GetAsync("status", TestContext.Current.CancellationToken);

        // Then
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task GivenAQueuedAnswerWithNoBody_WhenItIsServed_ThenTheResponseBodyIsEmpty()
    {
        // Given
        var handler = new ProgrammableHttpHandler();
        handler.Answer(HttpMethod.Delete, "/v1/subscriptions/sub_1", HttpStatusCode.NoContent);
        using var client = ClientOver(handler);

        // When
        using var response = await client.DeleteAsync("v1/subscriptions/sub_1", TestContext.Current.CancellationToken);

        // Then
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GivenTwoAnswersOnOnePath_WhenTheSameRequestIsMadeTwice_ThenTheyAreServedInTheOrderTheyWereQueued()
    {
        // Given
        var handler = new ProgrammableHttpHandler();
        handler.Answer(HttpMethod.Get, "/v1/prices", HttpStatusCode.ServiceUnavailable);
        handler.Answer(HttpMethod.Get, "/v1/prices", HttpStatusCode.OK, "[]");
        using var client = ClientOver(handler);

        // When
        using var first = await client.GetAsync("v1/prices", TestContext.Current.CancellationToken);
        using var second = await client.GetAsync("v1/prices", TestContext.Current.CancellationToken);

        // Then
        Assert.Equal(HttpStatusCode.ServiceUnavailable, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
    }

    [Fact]
    public async Task GivenAnAnswerForAPath_WhenTheRequestCarriesAQuery_ThenItStillMatchesOnThePathAlone()
    {
        // Given
        var handler = new ProgrammableHttpHandler();
        handler.Answer(HttpMethod.Get, "/v1/prices", HttpStatusCode.OK, "[]");
        using var client = ClientOver(handler);

        // When
        using var response = await client.GetAsync("v1/prices?active=true", TestContext.Current.CancellationToken);

        // Then
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("?active=true", Assert.Single(handler.Requests).Query);
    }

    [Fact]
    public async Task GivenAnAnswerForAMethod_WhenTheSamePathIsRequestedWithAnotherMethod_ThenItIsNotServed()
    {
        // Given
        var handler = new ProgrammableHttpHandler();
        handler.Answer(HttpMethod.Get, "/v1/checkouts/cs_1", HttpStatusCode.OK, "{}");
        using var client = ClientOver(handler);

        // When
        using var response = await client.DeleteAsync("v1/checkouts/cs_1", TestContext.Current.CancellationToken);

        // Then
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Single(handler.UnmatchedRequests);
    }

    [Fact]
    public async Task GivenNoQueuedAnswer_WhenARequestIsMade_ThenItIsAnsweredWithAServerErrorAndRecordedAsUnmatched()
    {
        // Given
        var handler = new ProgrammableHttpHandler();
        using var client = ClientOver(handler);

        // When
        using var response = await client.GetAsync("v1/unknown", TestContext.Current.CancellationToken);

        // Then
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var unmatched = Assert.Single(handler.UnmatchedRequests);
        Assert.Equal("/v1/unknown", unmatched.Path);
        Assert.False(unmatched.Matched);
        Assert.Same(unmatched, Assert.Single(handler.Requests));
    }

    [Fact]
    public async Task GivenAnAnswerAlreadyServed_WhenTheRequestIsMadeAgain_ThenItIsUnmatched()
    {
        // Given
        var handler = new ProgrammableHttpHandler();
        handler.Answer(HttpMethod.Get, "/v1/prices", HttpStatusCode.OK, "[]");
        using var client = ClientOver(handler);
        using var first = await client.GetAsync("v1/prices", TestContext.Current.CancellationToken);

        // When
        using var second = await client.GetAsync("v1/prices", TestContext.Current.CancellationToken);

        // Then
        Assert.Equal(HttpStatusCode.InternalServerError, second.StatusCode);
        Assert.Equal([true, false], handler.Requests.Select(request => request.Matched));
    }

    [Fact]
    public async Task GivenARequest_WhenItIsServed_ThenItsMethodPathHeadersAndBodyAreRecorded()
    {
        // Given
        var handler = new ProgrammableHttpHandler();
        handler.Answer(HttpMethod.Post, "/v1/subscriptions/sub_1/cancel", HttpStatusCode.OK, "{}");
        using var client = ClientOver(handler);
        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/subscriptions/sub_1/cancel")
        {
            Content = new StringContent("""{"at":"period_end"}""", Encoding.UTF8, "application/json")
        };
        request.Headers.Add("Idempotency-Key", "key-1");
        request.Headers.Add("Accept", ["application/json", "text/plain"]);

        // When
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Then
        var recorded = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, recorded.Method);
        Assert.Equal("/v1/subscriptions/sub_1/cancel", recorded.Path);
        Assert.Equal("", recorded.Query);
        Assert.Equal("key-1", recorded.Headers["idempotency-key"]);
        Assert.Equal("application/json, text/plain", recorded.Headers["Accept"]);
        Assert.StartsWith("application/json", recorded.Headers["Content-Type"]);
        Assert.Equal("""{"at":"period_end"}""", recorded.Body);
        Assert.True(recorded.Matched);
    }

    [Fact]
    public async Task GivenARequestWithNoBody_WhenItIsServed_ThenItIsRecordedWithANullBody()
    {
        // Given
        var handler = new ProgrammableHttpHandler();
        handler.Answer(HttpMethod.Get, "/v1/prices", HttpStatusCode.OK, "[]");
        using var client = ClientOver(handler);

        // When
        using var response = await client.GetAsync("v1/prices", TestContext.Current.CancellationToken);

        // Then
        Assert.Null(Assert.Single(handler.Requests).Body);
    }

    [Fact]
    public async Task GivenARequestWithARelativeUri_WhenItIsSentStraightToTheHandler_ThenItIsUnmatchedAndKeepsItsUri()
    {
        // Given
        var handler = new ProgrammableHttpHandler();
        handler.Answer(HttpMethod.Get, "/v1/prices", HttpStatusCode.OK, "[]");
        using var invoker = new HttpMessageInvoker(handler, disposeHandler: false);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("v1/prices", UriKind.Relative));

        // When
        using var response = await invoker.SendAsync(request, TestContext.Current.CancellationToken);

        // Then
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var unmatched = Assert.Single(handler.UnmatchedRequests);
        Assert.Equal("v1/prices", unmatched.Path);
        Assert.Equal("", unmatched.Query);
    }

    [Fact]
    public async Task GivenARequestWithNoUri_WhenItIsSentStraightToTheHandler_ThenItIsUnmatchedWithAnEmptyPath()
    {
        // Given
        var handler = new ProgrammableHttpHandler();
        using var invoker = new HttpMessageInvoker(handler, disposeHandler: false);
        using var request = new HttpRequestMessage();

        // When
        using var response = await invoker.SendAsync(request, TestContext.Current.CancellationToken);

        // Then
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("", Assert.Single(handler.UnmatchedRequests).Path);
    }

    [Fact]
    public async Task GivenAQueuedTimeout_WhenTheRequestIsMade_ThenHttpClientThrowsWhatItThrowsOnItsOwnTimeout()
    {
        // Given
        var handler = new ProgrammableHttpHandler();
        handler.AnswerTimeout(HttpMethod.Post, "/v1/checkouts");
        using var client = ClientOver(handler);

        // When
        var failure = await Record.ExceptionAsync(() =>
            client.PostAsync("v1/checkouts", new StringContent("{}"), TestContext.Current.CancellationToken));

        // Then
        var canceled = Assert.IsType<TaskCanceledException>(failure);
        Assert.IsType<TimeoutException>(canceled.InnerException);
        Assert.False(canceled.CancellationToken.IsCancellationRequested);
        Assert.True(Assert.Single(handler.Requests).Matched);
    }

    [Fact]
    public async Task GivenAQueuedNetworkFailure_WhenTheRequestIsMade_ThenHttpClientThrowsAConnectionFailure()
    {
        // Given
        var handler = new ProgrammableHttpHandler();
        handler.AnswerNetworkFailure(HttpMethod.Get, "/v1/prices");
        using var client = ClientOver(handler);

        // When
        var failure = await Record.ExceptionAsync(() =>
            client.GetAsync("v1/prices", TestContext.Current.CancellationToken));

        // Then
        var connection = Assert.IsType<HttpRequestException>(failure);
        Assert.Equal(HttpRequestError.ConnectionError, connection.HttpRequestError);
        Assert.Equal(SocketError.ConnectionRefused, Assert.IsType<SocketException>(connection.InnerException).SocketErrorCode);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task GivenTheCallersTokenIsCanceled_WhenARequestIsMade_ThenTheCallIsCanceledAndNothingIsServed()
    {
        // Given
        var handler = new ProgrammableHttpHandler();
        handler.Answer(HttpMethod.Get, "/v1/prices", HttpStatusCode.OK, "[]");
        using var client = ClientOver(handler);
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        // When
        var failure = await Record.ExceptionAsync(() => client.GetAsync("v1/prices", source.Token));

        // Then
        Assert.IsAssignableFrom<OperationCanceledException>(failure);
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("v1/prices")]
    public void GivenAPathThatDoesNotStartWithASlash_WhenAnAnswerIsQueued_ThenItThrows(string? path)
    {
        // Given
        var handler = new ProgrammableHttpHandler();

        // When / Then
        Assert.ThrowsAny<ArgumentException>(() => handler.Answer(HttpMethod.Get, path!, HttpStatusCode.OK));
        Assert.ThrowsAny<ArgumentException>(() => handler.AnswerTimeout(HttpMethod.Get, path!));
        Assert.ThrowsAny<ArgumentException>(() => handler.AnswerNetworkFailure(HttpMethod.Get, path!));
    }

    [Fact]
    public void GivenNoMethod_WhenAnAnswerIsQueued_ThenItThrows()
    {
        // Given
        var handler = new ProgrammableHttpHandler();

        // When / Then
        Assert.Throws<ArgumentNullException>(() => handler.Answer(null!, "/v1/prices", HttpStatusCode.OK));
    }

    [Fact]
    public void GivenAPathQueuedWithATrailingQuery_WhenItIsQueued_ThenItThrowsSoTheMistakeIsNotSilent()
    {
        // Given
        var handler = new ProgrammableHttpHandler();

        // When
        var failure = Record.Exception(() => handler.Answer(HttpMethod.Get, "/v1/prices?active=true", HttpStatusCode.OK));

        // Then
        Assert.IsType<ArgumentException>(failure);
    }

    [Fact]
    public async Task GivenManyRequestsAtOnce_WhenTheyAreServed_ThenEachQueuedAnswerIsServedExactlyOnce()
    {
        // Given
        var handler = new ProgrammableHttpHandler();
        for (var answer = 0; answer < 50; answer++)
        {
            handler.Answer(HttpMethod.Get, "/v1/prices", HttpStatusCode.OK, answer.ToString());
        }

        using var client = ClientOver(handler);

        // When
        var bodies = await Task.WhenAll(Enumerable.Range(0, 50).Select(_ =>
            client.GetStringAsync("v1/prices", TestContext.Current.CancellationToken)));

        // Then
        Assert.Equal(Enumerable.Range(0, 50).Select(answer => answer.ToString()).Order(), bodies.Order());
        Assert.Equal(50, handler.Requests.Count);
    }
}
