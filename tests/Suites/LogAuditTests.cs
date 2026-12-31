using System.Collections;
using Microsoft.Extensions.Logging;
using Xunit.Sdk;

namespace ArturRios.Billing.Testing.Tests.Suites;

[Trait("Category", "Unit")]
public class LogAuditTests
{
    private const string Rule = "Kit BR-16 (the contract's logging prohibition): expected no log line to carry a " +
                                "customer, subscription or checkout id, a reference, a key, a secret or a body the " +
                                "kit used, but ";

    private static (LogAudit Audit, Sentinels Sentinels, ILogger Logger) Arrange(Action<ILogger>? registering = null)
    {
        var capture = new LogCapture();
        var factory = LoggerFactory.Create(builder => builder.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        var logger = factory.CreateLogger("Provider.Api");
        registering?.Invoke(logger);
        var sentinels = new Sentinels("abcdef12");
        return (new LogAudit(capture, sentinels), sentinels, logger);
    }

    private static string Fault(LogAudit audit)
    {
        var failure = Record.Exception(audit.Verify);
        Assert.IsType<FailException>(failure);
        Assert.StartsWith(Rule, failure.Message);
        return failure.Message[Rule.Length..];
    }

    [Fact]
    public void GivenNoLogLine_WhenTheAuditIsHeld_ThenItPasses()
    {
        // Given
        var (audit, sentinels, _) = Arrange();
        sentinels.Next(SentinelKinds.SubscriptionId);
        audit.Watch("the fixture's webhook secret", "whsec_0123456789");
        audit.Sent("{\"Id\":\"evt_1\"}");

        // When
        var failure = Record.Exception(audit.Verify);

        // Then
        Assert.Null(failure);
    }

    public static TheoryData<SentinelKinds, string> Kinds => new()
    {
        { SentinelKinds.CustomerId, "a customer id" },
        { SentinelKinds.SubscriptionId, "a subscription id" },
        { SentinelKinds.CheckoutId, "a checkout id" },
        { SentinelKinds.Reference, "a reference" },
        { SentinelKinds.Key, "a key" },
        { SentinelKinds.Secret, "a secret" }
    };

    [Theory]
    [MemberData(nameof(Kinds))]
    public void GivenALineCarryingASentinel_WhenTheAuditIsHeld_ThenItFailsNamingTheKindAndNotTheValue(
        SentinelKinds kind, string named)
    {
        // Given
        var (audit, sentinels, logger) = Arrange();
        var value = sentinels.Next(kind);
        logger.LogInformation("Working on {Value}", value);

        // When
        var failure = Record.Exception(audit.Verify);

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Equal($"{Rule}a line logged at Information by 'Provider.Api' carries {named} in its message.",
            failure.Message);
        Assert.DoesNotContain(value, failure.Message);
    }

    [Theory]
    [InlineData("status")]
    [InlineData("event")]
    [InlineData("purchase")]
    [InlineData("plan")]
    public void GivenALineCarryingAValueOfTheKitsThatIsNoSentinel_WhenTheAuditIsHeld_ThenItPasses(string kind)
    {
        // Given: an undocumented status, an event id or a plan code the kit made, which a provider may log
        var (audit, sentinels, logger) = Arrange();
        sentinels.Next(SentinelKinds.SubscriptionId);
        logger.LogWarning("The API answered the undocumented {Value}", sentinels.Next(kind));

        // When
        var failure = Record.Exception(audit.Verify);

        // Then
        Assert.Null(failure);
    }

    [Fact]
    public void GivenALineThatCarriesNothingOfTheChecks_WhenTheAuditIsHeld_ThenItPasses()
    {
        // Given
        var (audit, sentinels, logger) = Arrange();
        sentinels.Next(SentinelKinds.SubscriptionId);
        audit.Watch("the fixture's webhook secret", "whsec_0123456789");
        audit.Sent("{\"Id\":\"evt_1\"}");
        using (logger.BeginScope(new Dictionary<string, object> { ["Operation"] = "CancelSubscription" }))
        {
            logger.LogError(new TimeoutException("The API did not answer."), "{Method} {Path} answered {Status}",
                "POST", "/v1/subscriptions/{id}", 504);
        }

        // When
        var failure = Record.Exception(audit.Verify);

        // Then
        Assert.Null(failure);
    }

    [Fact]
    public void GivenASentinelOfAnotherCheck_WhenTheAuditIsHeld_ThenItPasses()
    {
        // Given
        var (audit, _, logger) = Arrange();
        logger.LogInformation("Working on {Value}", new Sentinels("12345678").Next(SentinelKinds.SubscriptionId));

        // When
        var failure = Record.Exception(audit.Verify);

        // Then
        Assert.Null(failure);
    }

    [Fact]
    public void GivenASentinelInsideALongerText_WhenTheAuditIsHeld_ThenItIsFound()
    {
        // Given: an address with the id in its path, where the contract wants a path template
        var (audit, sentinels, logger) = Arrange();
        logger.LogDebug("GET {Url}",
            new Uri($"https://api.provider.example/v1/customers/{sentinels.Next(SentinelKinds.CustomerId)}/portal"));

        // When
        var fault = Fault(audit);

        // Then
        Assert.Equal("a line logged at Debug by 'Provider.Api' carries a customer id in its message.", fault);
    }

    [Fact]
    public void GivenASentinelInAnotherCase_WhenTheAuditIsHeld_ThenItIsNotFound()
    {
        // Given: a value is looked for as it is
        var (audit, sentinels, logger) = Arrange();
        logger.LogDebug("Working on {Value}", sentinels.Next(SentinelKinds.CheckoutId).ToUpperInvariant());

        // When
        var failure = Record.Exception(audit.Verify);

        // Then
        Assert.Null(failure);
    }

    [Fact]
    public void GivenAValueOfTheFixtures_WhenALineCarriesIt_ThenTheAuditFailsNamingWhatItIsAndNotTheValue()
    {
        // Given
        var (audit, _, logger) = Arrange();
        audit.Watch("the value of the setting KIT_ABCDEF12_API_KEY", "sk_fake_0123456789");
        logger.LogInformation("Calling the API with {ApiKey}", "sk_fake_0123456789");

        // When
        var fault = Fault(audit);

        // Then
        Assert.Equal("a line logged at Information by 'Provider.Api' carries the value of the setting " +
                     "KIT_ABCDEF12_API_KEY in its message.", fault);
        Assert.DoesNotContain("sk_fake", fault);
    }

    [Theory]
    [InlineData("1234567", false)]
    [InlineData("12345678", true)]
    public void GivenAValueOfTheFixtures_WhenItIsWatched_ThenItIsLookedForFromEightCharactersUp(string value,
        bool lookedFor)
    {
        // Given
        var (audit, _, logger) = Arrange();
        audit.Watch("the fixture's webhook secret", value);
        logger.LogInformation("Verifying under {Secret}", value);

        // When
        var failure = Record.Exception(audit.Verify);

        // Then
        Assert.Equal(lookedFor, failure is FailException);
        Assert.Equal(8, LogAudit.ShortestValue);
    }

    [Fact]
    public void GivenNoValue_WhenItIsWatched_ThenNothingIsLookedFor()
    {
        // Given: a fixture that gives no webhook secret
        var (audit, _, logger) = Arrange();
        audit.Watch("the fixture's webhook secret", null);
        logger.LogInformation("Verifying a webhook");

        // When
        var failure = Record.Exception(audit.Verify);

        // Then
        Assert.Null(failure);
    }

    [Fact]
    public void GivenAValueWatchedTwice_WhenALineCarriesIt_ThenItIsNamedAsItWasFirst()
    {
        // Given: the webhook secret is also the value of a setting
        var (audit, _, logger) = Arrange();
        audit.Watch("the fixture's webhook secret", "whsec_0123456789");
        audit.Watch("the value of the setting KIT_ABCDEF12_WEBHOOK_SECRET", "whsec_0123456789");
        logger.LogInformation("Verifying under {Secret}", "whsec_0123456789");

        // When
        var fault = Fault(audit);

        // Then
        Assert.Equal("a line logged at Information by 'Provider.Api' carries the fixture's webhook secret in its " +
                     "message.", fault);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("null", false)]
    [InlineData("{}", false)]
    [InlineData("[]", false)]
    [InlineData("{\"a\":1}", false)]
    [InlineData("{\"a\":12}", true)]
    [InlineData("kit: not a webhook {", true)]
    public void GivenABodyTheKitSent_WhenALineCarriesIt_ThenItIsLookedForFromEightCharactersUp(string body,
        bool lookedFor)
    {
        // Given
        var (audit, _, logger) = Arrange();
        audit.Sent(body);
        logger.LogWarning("The webhook {Body} is null or no event: {{}} []", body);

        // When
        var failure = Record.Exception(audit.Verify);

        // Then
        if (lookedFor)
        {
            Assert.IsType<FailException>(failure);
            Assert.Equal($"{Rule}a line logged at Warning by 'Provider.Api' carries a webhook body the kit sent in " +
                         "its message.", failure.Message);
            Assert.DoesNotContain(body, failure.Message);
        }
        else
        {
            Assert.Null(failure);
        }
    }

    [Fact]
    public void GivenALineCarryingASecretABodyAndASentinel_WhenTheAuditIsHeld_ThenTheSecretIsNamedThenTheBody()
    {
        // Given: a body holds the ids of its event, so it is looked for before them
        var (audit, sentinels, logger) = Arrange();
        var body = $"{{\"Subscription\":\"{sentinels.Next(SentinelKinds.SubscriptionId)}\"}}";
        audit.Sent(body);
        logger.LogInformation("Received {Body}", body);
        var (both, _, bothLogger) = Arrange();
        both.Sent(body);
        both.Watch("the fixture's webhook secret", "whsec_0123456789");
        bothLogger.LogInformation("Received {Body} under {Secret}", body, "whsec_0123456789");

        // When
        var bodyFault = Fault(audit);
        var secretFault = Fault(both);

        // Then
        Assert.EndsWith("carries a webhook body the kit sent in its message.", bodyFault);
        Assert.EndsWith("carries the fixture's webhook secret in its message.", secretFault);
    }

    [Fact]
    public void GivenTwoLeakingLines_WhenTheAuditIsHeld_ThenTheFirstWrittenIsReported()
    {
        // Given
        var (audit, sentinels, logger) = Arrange();
        var reference = sentinels.Next(SentinelKinds.Reference);
        var key = sentinels.Next(SentinelKinds.Key);
        logger.LogInformation("Serving");
        logger.LogWarning("Sending {Key}", key);
        logger.LogError("Opening for {Reference}", reference);

        // When
        var fault = Fault(audit);

        // Then
        Assert.Equal("a line logged at Warning by 'Provider.Api' carries a key in its message.", fault);
    }

    [Fact]
    public void GivenAStructuredValueTheMessageDoesNotShow_WhenItIsASentinel_ThenItIsFoundInTheArguments()
    {
        // Given
        var (audit, sentinels, logger) = Arrange();
        logger.Log(LogLevel.Information, default,
            new KeyValuePair<string, object?>[] { new("CustomerId", sentinels.Next(SentinelKinds.CustomerId)) }, null,
            (_, _) => "Opening the portal");

        // When
        var fault = Fault(audit);

        // Then
        Assert.Equal("a line logged at Information by 'Provider.Api' carries a customer id in its arguments.", fault);
    }

    public static TheoryData<string> HeldValues =>
    [
        "a list", "an array in a list", "a dictionary of texts", "a dictionary of objects", "an old dictionary",
        "a tuple", "an exception", "a record", "a list in a dictionary in a list"
    ];

    private static object Held(string how, string value) => how switch
    {
        "a list" => new List<string> { "first", value },
        "an array in a list" => new List<object> { 1, new[] { "first", value } },
        "a dictionary of texts" => new Dictionary<string, string> { ["Id"] = value },
        "a dictionary of objects" => new Dictionary<string, object?> { ["None"] = null, ["Id"] = value },
        "an old dictionary" => new Hashtable { ["Id"] = value },
        "a tuple" => ("Id", value),
        "an exception" => new InvalidOperationException($"No subscription {value}."),
        "a record" => new Sentinel(SentinelKinds.SubscriptionId, value),
        _ => new List<object> { new Dictionary<string, object> { ["Ids"] = new List<string> { value } } }
    };

    [Theory]
    [MemberData(nameof(HeldValues))]
    public void GivenAStructuredValueThatHoldsASentinel_WhenTheAuditIsHeld_ThenItIsFoundInTheArguments(string how)
    {
        // Given
        var (audit, sentinels, logger) = Arrange();
        logger.Log(LogLevel.Debug, default,
            new KeyValuePair<string, object?>[]
            {
                new("Attempt", 2), new("Nothing", null),
                new("Held", Held(how, sentinels.Next(SentinelKinds.SubscriptionId)))
            }, null, (_, _) => "Working");

        // When
        var fault = Fault(audit);

        // Then
        Assert.Equal("a line logged at Debug by 'Provider.Api' carries a subscription id in its arguments.", fault);
    }

    [Theory]
    [MemberData(nameof(HeldValues))]
    public void GivenAScopeThatHoldsASentinel_WhenALineIsWrittenInsideIt_ThenItIsFoundInTheScopes(string how)
    {
        // Given
        var (audit, sentinels, logger) = Arrange();
        using (logger.BeginScope("An outer scope with {Nothing}", "nothing of the check's"))
        {
            using (logger.BeginScope(Held(how, sentinels.Next(SentinelKinds.SubscriptionId))))
            {
                logger.LogInformation("Working");
            }
        }

        // When
        var fault = Fault(audit);

        // Then
        Assert.Equal("a line logged at Information by 'Provider.Api' carries a subscription id in its scopes.", fault);
    }

    [Fact]
    public void GivenAScopeWhoseMessageNamesASentinel_WhenALineIsWrittenInsideIt_ThenItIsFoundInTheScopes()
    {
        // Given
        var (audit, sentinels, logger) = Arrange();
        using (logger.BeginScope("Checkout {CheckoutId}", sentinels.Next(SentinelKinds.CheckoutId)))
        {
            logger.LogInformation("Working");
        }

        logger.LogInformation("Done");

        // When
        var fault = Fault(audit);

        // Then
        Assert.Equal("a line logged at Information by 'Provider.Api' carries a checkout id in its scopes.", fault);
    }

    [Fact]
    public void GivenAScopeThatHoldsASentinel_WhenNoLineIsWrittenInsideIt_ThenTheAuditPasses()
    {
        // Given
        var (audit, sentinels, logger) = Arrange();
        using (logger.BeginScope("Checkout {CheckoutId}", sentinels.Next(SentinelKinds.CheckoutId)))
        {
        }

        logger.LogInformation("Done");

        // When
        var failure = Record.Exception(audit.Verify);

        // Then
        Assert.Null(failure);
    }

    public static TheoryData<string> Exceptions =>
        ["its message", "its inner exception", "one of several", "its data", "the data of its inner exception"];

    private static Exception Thrown(string where, string value)
    {
        switch (where)
        {
            case "its message":
                return new InvalidOperationException($"No checkout for {value}.");
            case "its inner exception":
                return new InvalidOperationException("The call failed.", new ArgumentException($"Unknown {value}."));
            case "one of several":
                return new AggregateException(new TimeoutException(), new ArgumentException($"Unknown {value}."));
            case "its data":
                var carrying = new InvalidOperationException("The call failed.");
                carrying.Data["Reference"] = value;
                return carrying;
            default:
                var inner = new TimeoutException();
                inner.Data["Reference"] = value;
                return new InvalidOperationException("The call failed.", inner);
        }
    }

    [Theory]
    [MemberData(nameof(Exceptions))]
    public void GivenAnExceptionThatCarriesASentinel_WhenItIsLogged_ThenItIsFoundInTheException(string where)
    {
        // Given
        var (audit, sentinels, logger) = Arrange();
        logger.LogError(Thrown(where, sentinels.Next(SentinelKinds.Reference)), "Opening a checkout failed");

        // When
        var fault = Fault(audit);

        // Then
        Assert.Equal("a line logged at Error by 'Provider.Api' carries a reference in its exception.", fault);
    }

    [Fact]
    public void GivenASentinelInSeveralPlacesOfALine_WhenTheAuditIsHeld_ThenTheMessageIsNamed()
    {
        // Given: a message template writes its values into the message and keeps them as arguments
        var (audit, sentinels, logger) = Arrange();
        var id = sentinels.Next(SentinelKinds.SubscriptionId);
        using (logger.BeginScope(new Dictionary<string, object> { ["SubscriptionId"] = id }))
        {
            logger.LogError(new InvalidOperationException(id), "Working on {SubscriptionId}", id);
        }

        // When
        var fault = Fault(audit);

        // Then
        Assert.Equal("a line logged at Error by 'Provider.Api' carries a subscription id in its message.", fault);
    }

    [Fact]
    public void GivenAValueNestedDeeperThanTheAuditReads_WhenTheAuditIsHeld_ThenItIsNotFound()
    {
        // Given: lists in lists, one level more than the audit follows
        var (audit, sentinels, logger) = Arrange();
        object nested = sentinels.Next(SentinelKinds.SubscriptionId);
        for (var level = 0; level <= LogAudit.DeepestValue; level++)
        {
            nested = new List<object> { nested };
        }

        logger.Log(LogLevel.Debug, default, new KeyValuePair<string, object?>[] { new("Held", nested) }, null,
            (_, _) => "Working");

        // When
        var failure = Record.Exception(audit.Verify);

        // Then
        Assert.Null(failure);
    }

    [Fact]
    public void GivenAValueNestedAsDeepAsTheAuditReads_WhenTheAuditIsHeld_ThenItIsFound()
    {
        // Given
        var (audit, sentinels, logger) = Arrange();
        object nested = sentinels.Next(SentinelKinds.SubscriptionId);
        for (var level = 0; level < LogAudit.DeepestValue; level++)
        {
            nested = new List<object> { nested };
        }

        logger.Log(LogLevel.Debug, default, new KeyValuePair<string, object?>[] { new("Held", nested) }, null,
            (_, _) => "Working");

        // When
        var fault = Fault(audit);

        // Then
        Assert.EndsWith("carries a subscription id in its arguments.", fault);
    }

    [Fact]
    public void GivenValuesThatCannotBeRead_WhenTheAuditIsHeld_ThenItReadsTheRestAndDoesNotThrow()
    {
        // Given: a value that throws when written, one that writes nothing, and a list that throws when read
        var (audit, sentinels, logger) = Arrange();
        logger.Log(LogLevel.Debug, default,
            new KeyValuePair<string, object?>[]
            {
                new("Unwritable", new Unwritable()), new("Unwritten", new Unwritten()), new("Broken", new BrokenList())
            }, null, (_, _) => "Working");
        var clean = Record.Exception(audit.Verify);
        logger.Log(LogLevel.Debug, default,
            new KeyValuePair<string, object?>[]
            {
                new("Unwritable", new Unwritable()), new("Unwritten", new Unwritten()), new("Broken", new BrokenList()),
                new("Id", sentinels.Next(SentinelKinds.CustomerId))
            }, null, (_, _) => "Working");

        // When
        var fault = Fault(audit);

        // Then
        Assert.Null(clean);
        Assert.Equal("a line logged at Debug by 'Provider.Api' carries a customer id in its arguments.", fault);
    }

    [Theory]
    [InlineData(999, true)]
    [InlineData(1000, false)]
    public void GivenAListThatNeverEnds_WhenTheAuditIsHeld_ThenItReadsItsFirstThousandValuesAndEnds(int position,
        bool read)
    {
        // Given: a list with a sentinel at a position, and no end
        var (audit, sentinels, logger) = Arrange();
        var id = sentinels.Next(SentinelKinds.CheckoutId);
        logger.Log(LogLevel.Debug, default,
            new KeyValuePair<string, object?>[] { new("Endless", Endless(position, id)) }, null, (_, _) => "Working");

        // When
        var failure = Record.Exception(audit.Verify);

        // Then
        Assert.Equal(read, failure is FailException);
    }

    private static IEnumerable<string> Endless(int position, string value)
    {
        for (var index = 0; ; index++)
        {
            yield return index == position ? value : "nothing of the check's";
        }
    }

    [Fact]
    public void GivenALineWrittenDuringACall_WhenItLeaks_ThenTheFailureNamesTheOperation()
    {
        // Given
        var (audit, sentinels, logger) = Arrange();
        using (audit.During("GetPrices"))
        {
            logger.LogDebug("Serving");
        }

        using (audit.During("CancelSubscription"))
        {
            logger.LogDebug("Serving");
            logger.LogInformation("Canceling {Id}", sentinels.Next(SentinelKinds.SubscriptionId));
        }

        // When
        var fault = Fault(audit);

        // Then
        Assert.Equal("a line logged at Information by 'Provider.Api' during CancelSubscription carries a " +
                     "subscription id in its message.", fault);
    }

    [Fact]
    public void GivenALineWrittenInACallInsideAnother_WhenItLeaks_ThenTheFailureNamesTheOperation()
    {
        // Given: the kit's call of every operation opens a checkout through the call that opens one
        var (audit, sentinels, logger) = Arrange();
        var reference = sentinels.Next(SentinelKinds.Reference);
        using (audit.During("CreateCheckout"))
        {
            using (audit.During("CreateCheckout"))
            {
                logger.LogDebug("Serving");
            }

            logger.LogInformation("Opened for {Reference}", reference);
        }

        // When
        var fault = Fault(audit);

        // Then
        Assert.Equal("a line logged at Information by 'Provider.Api' during CreateCheckout carries a reference in " +
                     "its message.", fault);
    }

    [Fact]
    public void GivenALineWrittenOnceACallHasReturned_WhenItLeaks_ThenTheFailureNamesNoOperation()
    {
        // Given
        var (audit, sentinels, logger) = Arrange();
        var id = sentinels.Next(SentinelKinds.SubscriptionId);
        using (audit.During("CancelSubscription"))
        {
            logger.LogDebug("Serving");
        }

        logger.LogInformation("Canceled {Id}", id);

        // When
        var fault = Fault(audit);

        // Then
        Assert.Equal("a line logged at Information by 'Provider.Api' carries a subscription id in its message.",
            fault);
    }

    [Fact]
    public void GivenALineWrittenBeforeTheKitsFirstCall_WhenItLeaks_ThenTheFailureNamesNoOperation()
    {
        // Given
        var (audit, sentinels, logger) = Arrange();
        var id = sentinels.Next(SentinelKinds.CustomerId);
        logger.LogInformation("Warming up for {Id}", id);
        using (audit.During("CreatePortalSession"))
        {
            logger.LogDebug("Serving");
        }

        // When
        var fault = Fault(audit);

        // Then
        Assert.Equal("a line logged at Information by 'Provider.Api' carries a customer id in its message.", fault);
    }

    [Fact]
    public void GivenACallDisposedTwice_WhenALineIsWrittenInBetween_ThenTheCallEndedTheFirstTime()
    {
        // Given
        var (audit, sentinels, logger) = Arrange();
        var call = audit.During("CancelSubscription");
        logger.LogDebug("Serving");
        call.Dispose();
        logger.LogInformation("Canceled {Id}", sentinels.Next(SentinelKinds.SubscriptionId));
        call.Dispose();

        // When
        var fault = Fault(audit);

        // Then
        Assert.Equal("a line logged at Information by 'Provider.Api' carries a subscription id in its message.",
            fault);
    }

    [Fact]
    public void GivenALineWrittenBeforeTheCheckBegan_WhenItLeaks_ThenTheFailureSaysTheProviderWasBeingRegistered()
    {
        // Given: the audit begins once the provider is registered and built
        var (audit, _, logger) = Arrange(registering => registering.LogInformation("Built with {ApiKey}",
            "sk_fake_0123456789"));
        audit.Watch("the value of the setting KIT_ABCDEF12_API_KEY", "sk_fake_0123456789");
        using (audit.During("GetPrices"))
        {
            logger.LogDebug("Serving");
        }

        // When
        var fault = Fault(audit);

        // Then
        Assert.Equal("a line logged at Information by 'Provider.Api' while the provider was registered carries the " +
                     "value of the setting KIT_ABCDEF12_API_KEY in its message.", fault);
    }

    [Theory]
    [InlineData("KIT_ABCDEF12_API_KEY", true)]
    [InlineData("KIT_ABCDEF12_WEBHOOK_SECRET", true)]
    [InlineData("KIT_ABCDEF12_ACCESS_TOKEN", true)]
    [InlineData("KIT_ABCDEF12_PASSWORD", true)]
    [InlineData("kit_abcdef12_api_key", true)]
    [InlineData("KIT_ABCDEF12_PLANS", false)]
    [InlineData("KIT_ABCDEF12_COUPONS", false)]
    [InlineData("KIT_ABCDEF12_BASE_URL", false)]
    public void GivenASettingsName_WhenItIsRead_ThenItSaysWhetherTheSettingHoldsASecret(string name, bool secret)
    {
        // When
        var names = LogAudit.NamesASecret(name);

        // Then
        Assert.Equal(secret, names);
    }

    private sealed class Unwritable
    {
        public override string ToString() => throw new InvalidOperationException("This value cannot be written.");
    }

    private sealed class Unwritten
    {
        public override string? ToString() => null;
    }

    private sealed class BrokenList : IEnumerable
    {
        public IEnumerator GetEnumerator() => throw new InvalidOperationException("This list cannot be read.");
    }
}
