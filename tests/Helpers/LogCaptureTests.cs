using Microsoft.Extensions.Logging;

namespace ArturRios.Billing.Testing.Tests.Helpers;

[Trait("Category", "Unit")]
public class LogCaptureTests
{
    private static (LogCapture Capture, ILoggerFactory Factory) Install()
    {
        var capture = new LogCapture();
        var factory = LoggerFactory.Create(builder => builder.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        return (capture, factory);
    }

    [Fact]
    public void GivenAnInstalledCapture_WhenALineIsLoggedWithArguments_ThenTheLineIsRecordedWithItsArguments()
    {
        // Given
        var (capture, factory) = Install();
        var logger = factory.CreateLogger("Provider.Checkout");

        // When
        logger.LogInformation("Opened checkout {CheckoutId} for {Quantity} seats", "cs_123", 3);

        // Then
        var line = Assert.Single(capture.Lines);
        Assert.Equal("Provider.Checkout", line.Category);
        Assert.Equal(LogLevel.Information, line.Level);
        Assert.Equal("Opened checkout cs_123 for 3 seats", line.Message);
        Assert.Contains(line.Arguments, argument => argument is { Key: "CheckoutId", Value: "cs_123" });
        Assert.Contains(line.Arguments, argument => argument is { Key: "Quantity", Value: 3 });
        Assert.Null(line.Exception);
        Assert.Empty(line.Scopes);
    }

    [Fact]
    public void GivenAnInstalledCapture_WhenALineIsLoggedInsideScopes_ThenTheLineCarriesEveryOpenScopeOutermostFirst()
    {
        // Given
        var (capture, factory) = Install();
        var logger = factory.CreateLogger("Provider");

        // When
        using (logger.BeginScope("subscription {SubscriptionId}", "sub_9"))
        {
            using (logger.BeginScope(new Dictionary<string, object> { ["Attempt"] = 2 }))
            {
                logger.LogWarning("Retrying");
            }

            logger.LogWarning("Outer only");
        }

        logger.LogWarning("No scope");

        // Then
        Assert.Equal(3, capture.Lines.Count);
        Assert.Equal(2, capture.Lines[0].Scopes.Count);
        Assert.Equal("subscription sub_9", capture.Lines[0].Scopes[0]?.ToString());
        Assert.IsType<Dictionary<string, object>>(capture.Lines[0].Scopes[1]);
        Assert.Equal("subscription sub_9", Assert.Single(capture.Lines[1].Scopes)?.ToString());
        Assert.Empty(capture.Lines[2].Scopes);
    }

    [Fact]
    public void GivenAnInstalledCapture_WhenALineIsLoggedWithAnException_ThenTheExceptionIsRecorded()
    {
        // Given
        var (capture, factory) = Install();
        var failure = new HttpRequestException("connection refused");

        // When
        factory.CreateLogger("Provider").LogError(failure, "Call failed");

        // Then
        var line = Assert.Single(capture.Lines);
        Assert.Equal(LogLevel.Error, line.Level);
        Assert.Same(failure, line.Exception);
    }

    [Fact]
    public void GivenAnInstalledCapture_WhenATraceLineIsLogged_ThenItIsRecordedToo()
    {
        // Given
        var (capture, factory) = Install();

        // When
        factory.CreateLogger("Provider").LogTrace("Body {Body}", "{\"secret\":1}");

        // Then
        Assert.Equal(LogLevel.Trace, Assert.Single(capture.Lines).Level);
    }

    [Fact]
    public void GivenACapture_WhenItsLoggerIsAskedAboutAnyLevel_ThenEveryLevelButNoneIsEnabled()
    {
        // Given
        var logger = new LogCapture().CreateLogger("Provider");

        // When / Then
        foreach (var level in Enum.GetValues<LogLevel>().Where(level => level != LogLevel.None))
        {
            Assert.True(logger.IsEnabled(level));
        }

        Assert.False(logger.IsEnabled(LogLevel.None));
    }

    [Fact]
    public void GivenSeveralLoggers_WhenTheyLogInTurn_ThenTheLinesAreRecordedInTheOrderTheyWereWritten()
    {
        // Given
        var (capture, factory) = Install();
        var first = factory.CreateLogger("First");
        var second = factory.CreateLogger("Second");

        // When
        first.LogInformation("one");
        second.LogInformation("two");
        first.LogInformation("three");

        // Then
        Assert.Equal(["one", "two", "three"], capture.Lines.Select(line => line.Message));
        Assert.Equal(["First", "Second", "First"], capture.Lines.Select(line => line.Category));
    }

    [Fact]
    public void GivenALineWithAnEventId_WhenItIsLogged_ThenTheEventIdIsRecorded()
    {
        // Given
        var (capture, factory) = Install();

        // When
        factory.CreateLogger("Provider").Log(LogLevel.Debug, new EventId(42, "Checkout"), "Opened");

        // Then
        Assert.Equal(new EventId(42, "Checkout"), Assert.Single(capture.Lines).EventId);
    }

    [Fact]
    public void GivenAStateThatIsNotAnArgumentList_WhenItIsLogged_ThenTheLineHasNoArgumentsAndTheFormattedMessage()
    {
        // Given
        var capture = new LogCapture();
        var logger = capture.CreateLogger("Provider");

        // When
        logger.Log(LogLevel.Information, default, 7, null, (state, _) => $"state {state}");

        // Then
        var line = Assert.Single(capture.Lines);
        Assert.Equal("state 7", line.Message);
        Assert.Empty(line.Arguments);
    }

    [Fact]
    public void GivenLinesWereCaptured_WhenTheCaptureIsDisposed_ThenTheLinesStayReadable()
    {
        // Given
        var (capture, factory) = Install();
        factory.CreateLogger("Provider").LogInformation("kept");

        // When
        factory.Dispose();
        capture.Dispose();

        // Then
        Assert.Equal("kept", Assert.Single(capture.Lines).Message);
    }

    [Fact]
    public async Task GivenManyLoggersWritingAtOnce_WhenTheyFinish_ThenNoLineIsLost()
    {
        // Given
        var (capture, factory) = Install();
        var logger = factory.CreateLogger("Provider");

        // When
        await Task.WhenAll(Enumerable.Range(0, 8).Select(worker => Task.Run(() =>
        {
            for (var line = 0; line < 250; line++)
            {
                logger.LogInformation("worker {Worker} line {Line}", worker, line);
            }
        }, TestContext.Current.CancellationToken)));

        // Then
        Assert.Equal(2000, capture.Lines.Count);
    }
}
