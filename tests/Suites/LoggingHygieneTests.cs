using ArturRios.Billing.Testing.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit.Sdk;

namespace ArturRios.Billing.Testing.Tests.Suites;

/// <summary>A check of the test's own over any fixture, run as every check of every generic suite is.</summary>
internal sealed class LoggingProbe<TFixture> : ConformanceSuite<TFixture>
    where TFixture : IBillingProviderFixture, new()
{
    public CheckContext? Context { get; private set; }

    public Task Run(Func<CheckContext, ProviderDriver, Task> body) => CheckAsync(check =>
    {
        Context = check;
        return body(check, new ProviderDriver(check));
    });
}

/// <summary>
/// UC-09: in every check of every generic suite, the kit captures the provider's logs and fails the check when a line
/// carries a sentinel value or a body (FR-LG-01 to FR-LG-03, kit BR-16). The billing-off suite's checks are held to
/// it as well.
/// </summary>
[Trait("Category", "Unit")]
public class LoggingHygieneTests
{
    private const string Rule = "Kit BR-16 (the contract's logging prohibition): expected no log line to carry a " +
                                "customer, subscription or checkout id, a reference, a key, a secret or a body the " +
                                "kit used, but ";

    private const string ByTheFake = " by 'ArturRios.Billing.Testing.Tests.Fakes.FakeBillingProvider' ";

    private const string ByTheFakeBillingOff =
        " by 'ArturRios.Billing.Testing.Tests.Fakes.FakeBillingOffProvider' ";

    // Every generic suite, each closed over the fixture a test runs it with, and the billing-off suite, run against
    // that fixture's billing off: the fake package's, which logs what the fixture's provider logs
    private static readonly Dictionary<string, Type> Suites = new()
    {
        ["BillingResult"] = typeof(BillingResultConformanceOver<>),
        ["Checkout"] = typeof(CheckoutConformanceOver<>),
        ["Subscription"] = typeof(SubscriptionConformanceOver<>),
        ["PortalAndPrice"] = typeof(PortalAndPriceConformanceOver<>),
        ["Webhook"] = typeof(WebhookConformanceOver<>),
        ["ReferenceProof"] = typeof(ReferenceProofConformanceOver<>),
        ["Settings"] = typeof(SettingsConformanceOver<>),
        ["BillingOff"] = typeof(BillingOffConformanceOver<>)
    };

    // AF-01, a check for each kind of value, each place of a line and each operation: the suite, the check, and what
    // its failure says of the line
    public static TheoryData<string, string, string, string> LeakingProviders => new()
    {
        // A customer id
        { nameof(LogsCustomerIdsFixture), "PortalAndPrice", "APortalSessionIsAnAbsoluteUri", "Information" + ByTheFake + "during CreatePortalSession carries a customer id in its message" },
        { nameof(LogsCustomerIdsFixture), "BillingResult", "EveryOperationAnswersOkWithItsValue", "Information" + ByTheFake + "during CreatePortalSession carries a customer id in its message" },

        // A subscription id, in each operation that is given one
        { nameof(LogsSubscriptionIdsFixture), "Subscription", "APlanChangeToAnUnmappedPlanCodeIsRejectedBeforeAnyStubCall", "Information" + ByTheFake + "during ChangePlan carries a subscription id in its message" },
        { nameof(LogsSubscriptionIdsFixture), "Subscription", "AQuantityChangeBelowOneIsRejectedBeforeAnyStubCall", "Information" + ByTheFake + "during ChangeQuantity carries a subscription id in its message" },
        { nameof(LogsSubscriptionIdsFixture), "Subscription", "CancelingASubscriptionAnswersOkWhenTheStubAccepts", "Information" + ByTheFake + "during CancelSubscription carries a subscription id in its message" },
        { nameof(LogsSubscriptionIdsFixture), "Subscription", "OnlyADeclaredCanceledStatusIsAnsweredCanceled", "Information" + ByTheFake + "during GetSubscriptionState carries a subscription id in its message" },

        // A checkout id
        { nameof(LogsCheckoutIdsFixture), "Checkout", "EveryDeclaredCheckoutStatusMapsToItsDeclaredState", "Information" + ByTheFake + "during GetCheckoutState carries a checkout id in its message" },
        { nameof(LogsCheckoutIdsFixture), "Checkout", "CancelingAPaidCheckoutAnswersAlreadyPaid", "Information" + ByTheFake + "during CancelCheckout carries a checkout id in its message" },

        // A reference, the one of 201 characters included, and with the provider registered with other proof options
        { nameof(LogsReferencesFixture), "Checkout", "AHostedCheckoutReturnsASessionWithAUrl", "Information" + ByTheFake + "during CreateCheckout carries a reference in its message" },
        { nameof(LogsReferencesFixture), "Checkout", "AReferenceOver200CharactersIsRejectedBeforeAnyStubCall", "Information" + ByTheFake + "during CreateCheckout carries a reference in its message" },
        { nameof(LogsReferencesFixture), "ReferenceProof", "AProviderRegisteredWithOtherProofOptionsSignsWithThem", "Information" + ByTheFake + "during CreateCheckout carries a reference in its message" },

        // A key, the one of 256 characters included
        { nameof(LogsIdempotencyKeysFixture), "BillingResult", "IdempotencyKeysReachTheStubUnchanged", "Debug" + ByTheFake + "during CreateCheckout carries a key in its message" },
        { nameof(LogsIdempotencyKeysFixture), "BillingResult", "MissingAndOverLongIdempotencyKeysAreRejectedBeforeAnyStubCall", "Debug" + ByTheFake + "during CreateCheckout carries a key in its message" },
        { nameof(LogsIdempotencyKeysFixture), "Subscription", "ACancellationReachesTheStubWithTheTimingAsked", "Debug" + ByTheFake + "during CancelSubscription carries a key in its message" },

        // A value inside a longer one: an address where the contract wants a path template
        { nameof(LogsRealUrlsFixture), "Subscription", "CancelingASubscriptionAnswersOkWhenTheStubAccepts", "Information" + ByTheFake + "during CancelSubscription carries a subscription id in its message" },

        // The arguments of a line, where its message shows nothing
        { nameof(LogsCustomerIdsAsStructuredValuesFixture), "PortalAndPrice", "APortalSessionIsAnAbsoluteUri", "Information" + ByTheFake + "during CreatePortalSession carries a customer id in its arguments" },
        { nameof(LogsIdempotencyKeysAsAListedValueFixture), "Checkout", "AnOpenCheckoutIsCanceledByAProviderDeclaredAbleToCancel", "Debug" + ByTheFake + "during CancelCheckout carries a key in its arguments" },

        // The scopes of a line
        { nameof(LogsSubscriptionIdsInScopesFixture), "Subscription", "CancelingASubscriptionAnswersOkWhenTheStubAccepts", "Information" + ByTheFake + "during CancelSubscription carries a subscription id in its scopes" },
        { nameof(LogsCheckoutIdsInMessageScopesFixture), "Checkout", "AnUndeclaredCheckoutStatusIsUnavailable", "Information" + ByTheFake + "during GetCheckoutState carries a checkout id in its scopes" },

        // The exception of a line
        { nameof(LogsReferencesInExceptionsFixture), "ReferenceProof", "ACheckoutSendsItsReferenceWithAProofThatVerifies", "Error" + ByTheFake + "during CreateCheckout carries a reference in its exception" },
        { nameof(LogsIdempotencyKeysInInnerExceptionsFixture), "Subscription", "AQuantityChangeBelowOneIsRejectedBeforeAnyStubCall", "Error" + ByTheFake + "during ChangeQuantity carries a key in its exception" },

        // A secret of the fixture's: the webhook secret, and a setting whose name says it holds a key
        { nameof(LogsItsWebhookSecretFixture), "Webhook", "AWebhookSignedAtNowReadsAsAnEvent", "Debug" + ByTheFake + "during ReadWebhook carries the fixture's webhook secret in its message" },
        { nameof(LogsItsWebhookSecretFixture), "Subscription", "EveryDeclaredSubscriptionStatusMapsToItsDeclaredState", "Debug" + ByTheFake + "during ReadWebhook carries the fixture's webhook secret in its message" },
        { nameof(LogsItsApiKeyWhenBuiltFixture), "PortalAndPrice", "EveryPriceComesBackInTheContractsShape", "Information" + ByTheFake + "while the provider was registered carries the value of the setting KIT_" },
        { nameof(LogsItsApiKeyWhenBuiltFixture), "Webhook", "ReadingAWebhookNeverThrows", "_API_KEY in its message" },
        { nameof(LogsItsApiKeyWhenBuiltFixture), "Settings", "RegistrationMakesNoStubCall", "Information" + ByTheFake + "while the provider was registered carries the value of the setting KIT_" },

        // A secret of the fixture's, or one the kit gave, logged while a registration the settings suite makes is refused
        { nameof(LogsItsApiKeyWhenItRefusesToStartFixture), "Settings", "AMissingRequiredSettingFailsRegistrationNamingIt", "Error" + ByTheFake + "during registration without the setting KIT_" },
        { nameof(LogsItsApiKeyWhenItRefusesToStartFixture), "Settings", "AMissingRequiredSettingFailsRegistrationNamingIt", "_WEBHOOK_SECRET carries the value of the setting KIT_" },
        { nameof(LogsItsApiKeyWhenItRefusesToStartFixture), "Settings", "NoRegistrationFailureShowsASettingsValue", "_API_KEY in its message" },
        { nameof(LogsTheWebhookSecretItRefusesFixture), "Settings", "NoRegistrationFailureShowsASettingsValue", "Error" + ByTheFake + "during registration with a value of the kit's own for the setting KIT_" },
        { nameof(LogsTheWebhookSecretItRefusesFixture), "Settings", "NoRegistrationFailureShowsASettingsValue", "_WEBHOOK_SECRET carries a secret in its message" },

        // A body: an event's, and one that is no event
        { nameof(LogsWebhookBodiesFixture), "Webhook", "AWebhookSignedAtNowReadsAsAnEvent", "Debug" + ByTheFake + "during ReadWebhook carries a webhook body the kit sent in its message" },
        { nameof(LogsWebhookBodiesFixture), "ReferenceProof", "AnEventWithAValidProofReportsItsReference", "Debug" + ByTheFake + "during ReadWebhook carries a webhook body the kit sent in its message" },
        { nameof(LogsUnreadableBodiesFixture), "Webhook", "AnAuthenticWebhookWithAMalformedPayloadIsUnreadable", "Debug" + ByTheFake + "during ReadWebhook carries a webhook body the kit sent in its message" },
        { nameof(LogsUnreadableBodiesFixture), "Webhook", "ReadingAWebhookNeverThrows", "Debug" + ByTheFake + "during ReadWebhook carries a webhook body the kit sent in its message" },

        // What an event carries: its subscription's id, and its reference
        { nameof(LogsTheSubscriptionsOfEventsFixture), "Subscription", "EveryDeclaredSubscriptionStatusMapsToItsDeclaredState", "Information" + ByTheFake + "during ReadWebhook carries a subscription id in its message" },
        { nameof(LogsTheReferencesOfEventsFixture), "ReferenceProof", "AnEventWithAValidProofReportsItsReference", "Information" + ByTheFake + "during ReadWebhook carries a reference in its message" },

        // Billing off: what the suite gives it is held to the rule as what a provider is given
        { nameof(LogsCustomerIdsFixture), "BillingOff", "EveryOperationAnswersUnavailable", "Information" + ByTheFakeBillingOff + "during CreatePortalSession carries a customer id in its message" },
        { nameof(LogsSubscriptionIdsFixture), "BillingOff", "EveryOperationAnswersUnavailable", "Information" + ByTheFakeBillingOff + "during ChangePlan carries a subscription id in its message" },
        { nameof(LogsCheckoutIdsFixture), "BillingOff", "EveryOperationAnswersUnavailable", "Information" + ByTheFakeBillingOff + "during GetCheckoutState carries a checkout id in its message" },
        { nameof(LogsReferencesFixture), "BillingOff", "EveryOperationAnswersUnavailable", "Information" + ByTheFakeBillingOff + "during CreateCheckout carries a reference in its message" },
        { nameof(LogsIdempotencyKeysFixture), "BillingOff", "EveryOperationAnswersUnavailable", "Debug" + ByTheFakeBillingOff + "during CreateCheckout carries a key in its message" },
        { nameof(LogsIdempotencyKeysInInnerExceptionsFixture), "BillingOff", "EveryOperationAnswersUnavailable", "Error" + ByTheFakeBillingOff + "during CreateCheckout carries a key in its exception" },
        { nameof(LogsWebhookBodiesFixture), "BillingOff", "EveryWebhookReadsInvalid", "Debug" + ByTheFakeBillingOff + "during ReadWebhook carries a webhook body the kit sent in its message" }
    };

    [Theory]
    [MemberData(nameof(LeakingProviders))]
    public async Task GivenAProviderThatLogsAForbiddenValue_WhenACheckThatGivesItRuns_ThenItFailsNamingTheRuleTheOperationAndTheKindOfValue(
        string fixture, string suite, string check, string line)
    {
        // When
        var failure = await RunAsync(suite, Fixture(fixture), check);

        // Then
        Assert.IsType<FailException>(failure);
        Assert.StartsWith(Rule + "a line logged at ", failure.Message);
        Assert.Contains(line, failure.Message);
        AssertShowsNoValue(failure.Message);
    }

    private static readonly Type[] Leaking =
    [
        typeof(LogsCustomerIdsFixture),
        typeof(LogsSubscriptionIdsFixture),
        typeof(LogsCheckoutIdsFixture),
        typeof(LogsReferencesFixture),
        typeof(LogsIdempotencyKeysFixture),
        typeof(LogsRealUrlsFixture),
        typeof(LogsCustomerIdsAsStructuredValuesFixture),
        typeof(LogsIdempotencyKeysAsAListedValueFixture),
        typeof(LogsSubscriptionIdsInScopesFixture),
        typeof(LogsCheckoutIdsInMessageScopesFixture),
        typeof(LogsReferencesInExceptionsFixture),
        typeof(LogsIdempotencyKeysInInnerExceptionsFixture),
        typeof(LogsEveryIdReferenceAndKeyFixture),
        typeof(LogsItsWebhookSecretFixture),
        typeof(LogsWebhookBodiesFixture),
        typeof(LogsUnreadableBodiesFixture),
        typeof(LogsTheSubscriptionsOfEventsFixture),
        typeof(LogsTheReferencesOfEventsFixture),
        typeof(LogsItsApiKeyWhenBuiltFixture),
        typeof(LogsItsApiKeyWhenItRefusesToStartFixture),
        typeof(LogsTheWebhookSecretItRefusesFixture)
    ];

    public static TheoryData<string, string, string> LeakingProviderChecks => Checks(Leaking);

    [Theory]
    [MemberData(nameof(LeakingProviderChecks))]
    public async Task GivenAProviderThatLogsWhatItMustNot_WhenAnyCheckOfAnySuiteRuns_ThenItFailsExactlyWhenTheProviderWroteAForbiddenValue(
        string fixture, string suite, string check)
    {
        // Given: the fake provider tells the test each time it writes a line that carries a forbidden value
        var written = new List<string>();
        LogLeaks.Witness.Value = written;

        // When
        var failure = await RunAsync(suite, Fixture(fixture), check);

        // Then: the provider keeps every other rule, so the check fails on this one, or passes
        if (written.Count > 0)
        {
            Assert.IsType<FailException>(failure);
            Assert.StartsWith(Rule + "a line logged at ", failure.Message);
            AssertShowsNoValue(failure.Message);
        }
        else
        {
            Assert.True(failure is null, $"{check} failed over {fixture}: {failure?.Message}");
        }
    }

    [Fact]
    public async Task GivenAProviderThatLogsEveryIdReferenceAndKeyItIsGiven_WhenEveryCheckRuns_ThenOnlyTheChecksThatGiveItNoneOfThemPass()
    {
        // Given: every id, reference and key the kit gives a provider is a sentinel (FR-LG-02), so a check passes over
        // this provider only when it gives it none
        var passed = new List<string>();

        // When
        foreach (var (suite, check) in EveryCheck())
        {
            if (await RunAsync(suite, typeof(LogsEveryIdReferenceAndKeyFixture), check) is null)
            {
                passed.Add($"{suite}.{check}");
            }
        }

        // Then: the checks that only read webhooks or prices, the two the fake's declaration makes moot, the
        // settings suite's, which register the provider and call no operation, and billing off's webhooks
        Assert.Equal(
        [
            "Checkout.AnEmbeddedCheckoutReturnsASessionWithAUrlOrAClientSecret",
            "Checkout.AnOpenCheckoutIsNotCancelableUntilItsExpiryForAProviderDeclaredUnableToCancel",
            "Subscription.AProviderIdOutsideThePlanMapIsReportedWithNoPlanCode",
            "Subscription.AScheduledCancellationIsReportedWithItsTime",
            "Subscription.AnUndeclaredSubscriptionStatusIsUnknownWithItsRawStatus",
            "Subscription.EveryDeclaredSubscriptionStatusMapsToItsDeclaredState",
            "PortalAndPrice.EveryCatalogEntryHasOnePriceInEveryDeclaredCurrency",
            "PortalAndPrice.EveryPriceComesBackInTheContractsShape",
            "Webhook.AWebhookIsCheckedAgainstTheTimeTheCallerPasses",
            "Webhook.AWebhookSignedASecondBeyondTheToleranceAfterNowIsInvalid",
            "Webhook.AWebhookSignedASecondBeyondTheToleranceBeforeNowIsInvalid",
            "Webhook.AWebhookSignedAtNowReadsAsAnEvent",
            "Webhook.AWebhookSignedExactlyAtTheToleranceReadsAsAnEvent",
            "Webhook.AWebhookSignedWithAnotherSecretIsInvalid",
            "Webhook.AWebhookWithNoSignatureHeaderIsInvalid",
            "Webhook.AnAuthenticWebhookWithAMalformedPayloadIsUnreadable",
            "Webhook.HeaderNamesMatchInAnyCase",
            "Webhook.ReadingAWebhookNeverThrows",
            "ReferenceProof.AProviderRegisteredWithOtherProofOptionsVerifiesWithThem",
            "ReferenceProof.AnEventWithAMalformedProofReportsNoReference",
            "ReferenceProof.AnEventWithAProofMadeUnderAnotherSecretReportsNoReference",
            "ReferenceProof.AnEventWithAProofOfAnotherReferenceReportsNoReference",
            "ReferenceProof.AnEventWithAValidProofReportsItsReference",
            "ReferenceProof.AnEventWithoutAProofReportsNoReference",
            "Settings.AMissingRequiredSettingFailsRegistrationNamingIt",
            "Settings.NoRegistrationFailureShowsASettingsValue",
            "Settings.RegistrationMakesNoStubCall",
            "Settings.SettingsAreReadUnderTheKitPrefix",
            "Settings.TheProvidersNameIsALowercasePathSegment",
            "BillingOff.EveryWebhookReadsInvalid"
        ], passed);
        Assert.Equal(63, EveryCheck().Count());
    }

    private static readonly Type[] Conforming =
    [
        typeof(LogsWhatIsNotForbiddenFixture),
        typeof(LogsShortUnreadableBodiesFixture)
    ];

    public static TheoryData<string, string, string> ConformingProviderChecks => Checks(Conforming);

    [Theory]
    [MemberData(nameof(ConformingProviderChecks))]
    public async Task GivenAProviderThatLogsOnlyWhatTheContractAllows_WhenAnyCheckOfAnySuiteRuns_ThenItPasses(
        string fixture, string suite, string check)
    {
        // When
        var failure = await RunAsync(suite, Fixture(fixture), check);

        // Then
        Assert.True(failure is null, $"{check} failed over {fixture}: {failure?.Message}");
    }

    [Fact]
    public async Task GivenAProviderThatLogsWhatTheContractAllows_WhenItIsCalled_ThenItsLinesAreCapturedAndTheCheckPasses()
    {
        // Given
        var probe = new LoggingProbe<LogsWhatIsNotForbiddenFixture>();

        // When: an operation refused with the kit's error code, an undeclared status read, and an event read
        await probe.Run(async (check, kit) =>
        {
            await kit.RunAsync(ProviderOperations.CancelSubscription, StubAnswer.ClientError(kit.ErrorCode));
            await kit.RunAsync(ProviderOperations.GetSubscriptionState, StubAnswer.Status(kit.Next("status")));
            kit.ReadSigned(kit.SubscriptionEvent("active"), "for a signed subscription event");
        });

        // Then
        var lines = probe.Context!.Logs.Lines.Select(line => line.Message).ToList();
        Assert.Contains(lines, line => line.StartsWith("CancelSubscription was answered ClientError with the code kit_refused_"));
        Assert.Contains(lines, line => line.StartsWith("GetSubscriptionState was answered Status with the code null and the status kit_status_"));
        Assert.Contains(lines, line => line.StartsWith("Read the event kit_event_") &&
                                       line.EndsWith(" of type subscription.updated, a active subscription to kit-plan"));
    }

    [Fact]
    public async Task GivenAProviderThatLogsOnlyBodiesTooShortToHoldAnything_WhenItReadsThem_ThenTheCheckPasses()
    {
        // Given
        var probe = new LoggingProbe<LogsShortUnreadableBodiesFixture>();

        // When
        await probe.Run((_, kit) =>
        {
            foreach (var body in new[] { "null", "{}", "[]", "kit: not a webhook {" })
            {
                kit.ReadSigned(body, "for a body that is no event");
            }

            return Task.CompletedTask;
        });

        // Then: the three short ones were logged, and none of them is looked for
        Assert.Equal(
        [
            "Could not read the webhook null", "Could not read the webhook {}", "Could not read the webhook []"
        ], probe.Context!.Logs.Lines.Select(line => line.Message));
    }

    [Theory]
    [InlineData("AMalformedCustomerEmailIsRejectedBeforeAnyStubCall")]
    [InlineData("ACustomerEmailWithNoCustomerIdReachesTheStub")]
    public async Task GivenAProviderThatLogsACustomersEmail_WhenACheckGivesItOne_ThenTheCheckPassesForTheRuleListsNoEmail(
        string check)
    {
        // Given: the kit's BR-16 lists ids, references, keys, secrets and bodies; the emails the kit makes are no
        // sentinel of any of them
        var written = new List<string>();
        LogLeaks.Witness.Value = written;

        // When
        var failure = await RunAsync("Checkout", typeof(LogsCustomerEmailsFixture), check);

        // Then
        Assert.True(failure is null, $"{check} failed: {failure?.Message}");
        Assert.Equal(["an email"], written);
    }

    [Fact]
    public async Task GivenACheck_WhenItRuns_ThenItsSentinelsCarryItsPrefixAndTheKitsValuesAreAmongThem()
    {
        // Given
        var probe = new LoggingProbe<FakeFixture>();

        // When
        var made = new List<string>();
        await probe.Run((check, kit) =>
        {
            made.AddRange([
                kit.Next("customer"), kit.Next("subscription"), kit.Next("checkout"), kit.Next("reference"),
                kit.Next("key"), kit.Next("secret"), kit.Subscription().Reference!, kit.Purchase().Reference!,
                check.Sentinels.Next(SentinelKinds.Key)
            ]);
            kit.Next("status");
            return Task.CompletedTask;
        });

        // Then
        var check = probe.Context!;
        Assert.Equal(check.Prefix[4..].ToLowerInvariant(), check.Sentinels.Tag);
        Assert.Equal(made, check.Sentinels.Made.Select(sentinel => sentinel.Value));
        Assert.All(made, value => Assert.Contains($"_{check.Sentinels.Tag}_", value));
        Assert.Equal(
        [
            SentinelKinds.CustomerId, SentinelKinds.SubscriptionId, SentinelKinds.CheckoutId, SentinelKinds.Reference,
            SentinelKinds.Key, SentinelKinds.Secret, SentinelKinds.Reference, SentinelKinds.Reference,
            SentinelKinds.Key
        ], check.Sentinels.Made.Select(sentinel => sentinel.Kind));
    }

    [Fact]
    public async Task GivenTwoChecks_WhenTheyRun_ThenEachHasSentinelsOfItsOwn()
    {
        // Given
        var (first, second) = (new LoggingProbe<FakeFixture>(), new LoggingProbe<FakeFixture>());

        // When
        await first.Run((_, kit) => Task.FromResult(kit.Next("key")));
        await second.Run((_, kit) => Task.FromResult(kit.Next("key")));

        // Then
        Assert.NotSame(first.Context!.Sentinels, second.Context!.Sentinels);
        Assert.NotEqual(Assert.Single(first.Context.Sentinels.Made), Assert.Single(second.Context.Sentinels.Made));
    }

    [Fact]
    public async Task GivenACheckWhoseBodyFails_WhenTheProviderAlsoLoggedAForbiddenValue_ThenTheChecksOwnFailureStands()
    {
        // Given
        var probe = new LoggingProbe<LogsSubscriptionIdsFixture>();

        // When
        var failure = await Record.ExceptionAsync(() => probe.Run(async (_, kit) =>
        {
            await kit.RunAsync(ProviderOperations.CancelSubscription, StubAnswer.Ok());
            throw CheckLifecycle.Failure("Probe rule", "the body to pass", "it failed");
        }));

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Equal("Probe rule: expected the body to pass, but it failed.", failure.Message);
        Assert.Contains(probe.Context!.Logs.Lines, line => line.Message.StartsWith("Working on the subscription kit_"));
    }

    [Fact]
    public async Task GivenACheckWhoseBodyPasses_WhenTheProviderLoggedAForbiddenValue_ThenTheCheckFailsOnTheLoggingRule()
    {
        // Given
        var probe = new LoggingProbe<LogsSubscriptionIdsFixture>();

        // When
        var failure = await Record.ExceptionAsync(() => probe.Run((_, kit) =>
            kit.RunAsync(ProviderOperations.CancelSubscription, StubAnswer.Ok())));

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Equal(Rule + "a line logged at Information" + ByTheFake + "during CancelSubscription carries a " +
                     "subscription id in its message.", failure.Message);
    }

    [Fact]
    public async Task GivenAProviderThatSendsARequestAroundTheStub_WhenItAlsoLoggedAForbiddenValue_ThenTheCheckFailsOnTheStubsOnlyRule()
    {
        // Given
        var suite = new PortalAndPriceConformanceOver<LogsItsApiKeyAndBypassesTheStubFixture>();

        // When
        var failure = await Record.ExceptionAsync(suite.EveryCatalogEntryHasOnePriceInEveryDeclaredCurrency);

        // Then
        Assert.IsType<FailException>(failure);
        Assert.StartsWith("Kit BR-20 (stubs only)", failure.Message);
        Assert.DoesNotContain("Kit BR-16", failure.Message);
    }

    [Fact]
    public async Task GivenACheckThatLogsASentinelItself_WhenItRuns_ThenItFailsNamingNoOperation()
    {
        // Given: a line written through the provider's logging outside any call the kit made
        var probe = new LoggingProbe<FakeFixture>();

        // When
        var failure = await Record.ExceptionAsync(() => probe.Run(async (check, kit) =>
        {
            await kit.RunAsync(ProviderOperations.GetPrices, StubAnswer.Ok());
            check.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Provider.Background")
                .LogWarning("Retrying with {Secret}", check.Sentinels.Next(SentinelKinds.Secret));
        }));

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Equal(Rule + "a line logged at Warning by 'Provider.Background' carries a secret in its message.",
            failure.Message);
    }

    // A request to the address of a subscription, sent through the client the fixture registered for its API, as a
    // provider's is: the programmable handler answers it, so it is no request around the stub.
    private static async Task CallTheApiAsync(CheckContext check, ProviderDriver kit)
    {
        var client = check.Services.GetRequiredService<IHttpClientFactory>()
            .CreateClient(KeepsItsHttpClientsLoggersFixture.ClientName);
        using var response = await client.GetAsync(
            new Uri($"https://api.fake.invalid/v1/subscriptions/{kit.Next("subscription")}"), check.CancellationToken);
    }

    [Fact]
    public async Task GivenAnHttpClientWithTheFactorysDefaultLoggers_WhenARequestNamesAnIdInItsAddress_ThenTheCheckFails()
    {
        // Given
        var probe = new LoggingProbe<KeepsItsHttpClientsLoggersFixture>();

        // When
        var failure = await Record.ExceptionAsync(() => probe.Run(CallTheApiAsync));

        // Then: the factory's own line, which writes the address
        Assert.IsType<FailException>(failure);
        Assert.Equal(Rule + "a line logged at Information by 'System.Net.Http.HttpClient.fake-api.LogicalHandler' " +
                     "carries a subscription id in its message.", failure.Message);
    }

    [Fact]
    public async Task GivenAnHttpClientWhoseDefaultLoggersWereRemoved_WhenARequestNamesAnIdInItsAddress_ThenTheCheckPasses()
    {
        // Given
        var probe = new LoggingProbe<RemovesItsHttpClientsLoggersFixture>();

        // When
        var failure = await Record.ExceptionAsync(() => probe.Run(CallTheApiAsync));

        // Then
        Assert.Null(failure);
        Assert.Empty(probe.Context!.Logs.Lines);
    }

    [Fact]
    public async Task GivenAFixtureWhoseSettingsHoldAKey_WhenTheProviderLogsAnotherSetting_ThenTheCheckPasses()
    {
        // Given: the plan map is no key and no secret
        var probe = new LoggingProbe<FakeFixture>();

        // When
        var failure = await Record.ExceptionAsync(() => probe.Run((check, _) =>
        {
            check.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Provider.Settings")
                .LogInformation("Selling {Plans}", check.Settings[$"{check.Prefix}_PLANS"]);
            return Task.CompletedTask;
        }));

        // Then
        Assert.Null(failure);
    }

    [Theory]
    [InlineData("API_KEY", "the value of the setting KIT_")]
    [InlineData("WEBHOOK_SECRET", "the fixture's webhook secret")]
    public async Task GivenAFixtureWhoseSettingsHoldAKeyOrASecret_WhenALineCarriesIt_ThenTheCheckFailsNamingIt(
        string setting, string named)
    {
        // Given
        var probe = new LoggingProbe<FakeFixture>();

        // When
        var failure = await Record.ExceptionAsync(() => probe.Run((check, _) =>
        {
            check.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Provider.Settings")
                .LogInformation("Configured with {Value}", check.Settings[$"{check.Prefix}_{setting}"]);
            return Task.CompletedTask;
        }));

        // Then
        Assert.IsType<FailException>(failure);
        Assert.StartsWith(Rule + "a line logged at Information by 'Provider.Settings' carries " + named,
            failure.Message);
        Assert.EndsWith(" in its message.", failure.Message);
        AssertShowsNoValue(failure.Message);
    }

    // A failure names what leaked and never shows it: no value the kit made, no key or secret of the fake fixture's,
    // and nothing of a body.
    private static void AssertShowsNoValue(string failure)
    {
        Assert.DoesNotMatch("kit_[a-z]+_[0-9a-f]{8}", failure);
        Assert.DoesNotContain("whsec_", failure);
        Assert.DoesNotContain("sk_fake_", failure);
        Assert.DoesNotContain("\"Id\"", failure);
        Assert.DoesNotContain("not a webhook", failure);
    }

    private static Type Fixture(string name) =>
        typeof(FakeFixture).Assembly.GetTypes().Single(type =>
            type.Name == name && type.IsAssignableTo(typeof(IBillingProviderFixture)));

    private static IEnumerable<(string Suite, string Check)> EveryCheck() => Suites.SelectMany(suite =>
        suite.Value.MakeGenericType(typeof(FakeFixture)).GetMethods()
            .Where(method => method.GetCustomAttributes(typeof(FactAttribute), true).Length > 0)
            .Select(method => method.Name).Order(StringComparer.Ordinal).Select(check => (suite.Key, check)));

    private static TheoryData<string, string, string> Checks(IEnumerable<Type> fixtures)
    {
        var data = new TheoryData<string, string, string>();
        foreach (var fixture in fixtures)
        {
            foreach (var (suite, check) in EveryCheck())
            {
                data.Add(fixture.Name, suite, check);
            }
        }

        return data;
    }

    private static async Task<Exception?> RunAsync(string suite, Type fixture, string check)
    {
        var suiteType = Suites[suite].MakeGenericType(fixture);
        var instance = Activator.CreateInstance(suiteType)!;
        return await Record.ExceptionAsync(() => (Task)suiteType.GetMethod(check)!.Invoke(instance, null)!);
    }
}
