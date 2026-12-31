using ArturRios.Billing.Testing.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit.Sdk;

namespace ArturRios.Billing.Testing.Tests.Suites;

/// <summary>
/// The billing-off suite against the fake package's billing off, as the fixture's breaks make it, in place of the
/// library's; internal, so xUnit does not discover it.
/// </summary>
internal sealed class BillingOffConformanceOver<TFixture> : BillingOffConformance where TFixture : FakeFixture, new()
{
    private protected override void RegisterBillingOff(IServiceCollection services) =>
        new TFixture().RegisterBillingOff(services);
}

/// <summary>The billing-off suite against a billing off of the test's own making, in place of the library's.</summary>
internal sealed class BillingOffConformanceWith(Func<IServiceProvider, IBillingProvider> billingOff)
    : BillingOffConformance
{
    private protected override void RegisterBillingOff(IServiceCollection services) =>
        services.AddSingleton(billingOff);
}

/// <summary>The billing-off suite as it ships, which also tells the test what it registered.</summary>
internal sealed class BillingOffConformanceProbe : BillingOffConformance
{
    public List<ServiceDescriptor> Registered { get; } = [];

    private protected override void RegisterBillingOff(IServiceCollection services)
    {
        var before = services.Count;
        base.RegisterBillingOff(services);
        Registered.AddRange(services.Skip(before));
    }
}

/// <summary>
/// The kit's own run of the suite, as a test project runs it: derived with nothing to supply, against the library's
/// <see cref="NullBillingProvider"/> (FR-NB-03).
/// </summary>
public sealed class NullProviderBillingOffConformance : BillingOffConformance;

[Trait("Category", "Unit")]
public class BillingOffConformanceTests
{
    private const string Operations = "EveryOperationAnswersUnavailable";
    private const string Webhooks = "EveryWebhookReadsInvalid";

    private const string Rule = "Core BR-25 (billing off): expected ";

    // The webhooks the suite reads, in the order it reads them
    private static readonly string[] WebhooksRead =
    [
        "a webhook with no header and an empty body",
        "a webhook with no header and an event's body",
        "a webhook with no header and a body that is no document",
        "a webhook with a signature header and an empty body",
        "a webhook with a signature header and an event's body",
        "a webhook with a signature header and a body that is no document"
    ];

    [Fact]
    public async Task GivenABillingOffThatAnswersOk_WhenTheBillingOffSuiteRuns_ThenTheCheckFailsNamingCoreBr25()
    {
        // Given: the billing-off suite, run against a billing off that answers its calls
        var suite = new BillingOffConformanceOver<BillingOffAnswersOkFixture>();

        // When: the check of the operations runs
        var failure = await Record.ExceptionAsync(suite.EveryOperationAnswersUnavailable);

        // Then: it fails, and says which rule was broken and by which operation
        Assert.IsType<FailException>(failure);
        Assert.Equal("Core BR-25 (billing off): expected CreateCheckout with billing off to answer Unavailable, but it " +
                     "answered Ok with a CheckoutSession.", failure.Message);
    }

    [Fact]
    public async Task GivenTheSuiteAsItShips_WhenItsChecksRun_ThenTheyPassAgainstTheLibrarysNullProvider()
    {
        // Given: the concrete suite, with no fixture and nothing derived (FR-NB-03)
        var suite = new BillingOffConformance();

        // When / Then
        await suite.EveryOperationAnswersUnavailable();
        await suite.EveryWebhookReadsInvalid();
    }

    [Fact]
    public async Task GivenTheSuiteAsItShips_WhenACheckRuns_ThenItRegistersBillingOffWithTheLibrarysOwnRegistration()
    {
        // Given
        var suite = new BillingOffConformanceProbe();

        // When
        await suite.EveryOperationAnswersUnavailable();

        // Then: what AddNullBilling registers, and nothing else
        var registered = Assert.Single(suite.Registered);
        Assert.Equal(typeof(IBillingProvider), registered.ServiceType);
        Assert.Equal(typeof(NullBillingProvider), registered.ImplementationType);
        Assert.Equal(ServiceLifetime.Singleton, registered.Lifetime);
    }

    public static TheoryData<string, string, Func<Task>> RuleBreakingBillingOff => new()
    {
        // AF-01: an operation answers other than Unavailable
        { "Core BR-25", "CreateCheckout with billing off to answer Unavailable, but it answered Ok with a CheckoutSession.", () => Over<BillingOffAnswersOkFixture>().EveryOperationAnswersUnavailable() },
        { "Core BR-25", "CreateCheckout with billing off to answer Unavailable, but it answered Rejected with fake_billing_off.", () => Over<BillingOffRejectsFixture>().EveryOperationAnswersUnavailable() },
        { "Core BR-25", "CreateCheckout with billing off to answer Unavailable, but it threw NotSupportedException: Billing is off..", () => Over<BillingOffThrowsFixture>().EveryOperationAnswersUnavailable() },

        // AF-01: a webhook reads other than Invalid
        { "Core BR-25", "ReadWebhook with billing off to read Invalid from a webhook with no header and an empty body, but it read Unreadable.", () => Over<BillingOffReadsWebhooksUnreadableFixture>().EveryWebhookReadsInvalid() },
        { "Core BR-25", "ReadWebhook with billing off to read Invalid from a webhook with no header and an empty body, but it read an event about no subscription.", () => Over<BillingOffReadsWebhooksAsEventsFixture>().EveryWebhookReadsInvalid() },
        { "Core BR-25", "ReadWebhook with billing off to read Invalid from a webhook with no header and an empty body, but it threw NotSupportedException: Billing is off..", () => Over<BillingOffThrowsOnWebhooksFixture>().EveryWebhookReadsInvalid() },
        { "Core BR-25", "ReadWebhook with billing off to read Invalid from a webhook with no header and an empty body, but it answered no reading.", () => Over<BillingOffAnswersNoReadingFixture>().EveryWebhookReadsInvalid() },

        // A billing off that is not registered, or cannot be without a setting
        { "Core BR-25", "billing off to register an IBillingProvider, but it registered none.", () => Over<RegistersNoBillingOffFixture>().EveryOperationAnswersUnavailable() },
        { "Core BR-25", "billing off to register an IBillingProvider, but it registered none.", () => Over<RegistersNoBillingOffFixture>().EveryWebhookReadsInvalid() },
        { "Core BR-25", "billing off to register with no setting, but registering threw InvalidOperationException: The setting FAKE_MODE is required and is not set..", () => Over<BillingOffNeedsASettingFixture>().EveryOperationAnswersUnavailable() },
        { "Core BR-25", "billing off to register with no setting, but registering threw InvalidOperationException: The setting FAKE_MODE is required and is not set..", () => Over<BillingOffNeedsASettingFixture>().EveryWebhookReadsInvalid() },

        // Kit BR-20: a billing off that sends a request, which no stub is there to answer
        { "Kit BR-20", "every request to reach a stub, and billing off has none, but one was sent around it: GET https://api.fake.invalid/v1/prices.", () => Over<BillingOffCallsItsApiFixture>().EveryOperationAnswersUnavailable() },

        // Kit BR-16: a billing off that logs what the kit gave it
        { "Kit BR-16", "a line logged at Information by 'ArturRios.Billing.Testing.Tests.Fakes.FakeBillingOffProvider' during ChangePlan carries a subscription id in its message.", () => Over<LogsSubscriptionIdsFixture>().EveryOperationAnswersUnavailable() },
        { "Kit BR-16", "a line logged at Debug by 'ArturRios.Billing.Testing.Tests.Fakes.FakeBillingOffProvider' during ReadWebhook carries a webhook body the kit sent in its message.", () => Over<LogsWebhookBodiesFixture>().EveryWebhookReadsInvalid() }
    };

    [Theory]
    [MemberData(nameof(RuleBreakingBillingOff))]
    public async Task GivenABillingOffBreakingARule_WhenItsCheckRuns_ThenTheCheckFailsNamingTheRuleAndTheOperation(
        string rule, string fault, Func<Task> check)
    {
        // When
        var failure = await Record.ExceptionAsync(check);

        // Then
        Assert.IsType<FailException>(failure);
        Assert.StartsWith(rule, failure.Message);
        Assert.EndsWith(fault, failure.Message);
        AssertShowsNoValue(failure.Message);
    }

    public static TheoryData<ProviderOperations, ProviderBreaks, string> OneOperationBroken
    {
        get
        {
            var data = new TheoryData<ProviderOperations, ProviderBreaks, string>();
            foreach (var operation in Enum.GetValues<ProviderOperations>())
            {
                data.Add(operation, ProviderBreaks.BillingOffAnswersOk, $"answered Ok with {OkValue(operation)}");
                data.Add(operation, ProviderBreaks.BillingOffRejects, "answered Rejected with fake_billing_off");
                data.Add(operation, ProviderBreaks.BillingOffThrows, "threw NotSupportedException: Billing is off.");
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(OneOperationBroken))]
    public async Task GivenABillingOffThatAnswersOneOperationOtherwise_WhenTheOperationsCheckRuns_ThenItFailsNamingThatOperation(
        ProviderOperations operation, ProviderBreaks breaks, string answer)
    {
        // Given: every other operation answers Unavailable, so the check fails only if it calls this one (FR-NB-01)
        var suite = With(breaks, only: operation);

        // When
        var failure = await Record.ExceptionAsync(suite.EveryOperationAnswersUnavailable);

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Equal($"{Rule}{operation} with billing off to answer Unavailable, but it {answer}.", failure.Message);
    }

    [Theory]
    [MemberData(nameof(OneOperationBroken))]
    public async Task GivenABillingOffThatAnswersOneOperationOtherwise_WhenTheWebhooksCheckRuns_ThenItPasses(
        ProviderOperations operation, ProviderBreaks breaks, string answer)
    {
        // Given
        var suite = With(breaks, only: operation);

        // When
        var failure = await Record.ExceptionAsync(suite.EveryWebhookReadsInvalid);

        // Then: reading a webhook is no operation
        Assert.True(failure is null, $"A billing off that {answer} for {operation} failed: {failure?.Message}");
    }

    public static TheoryData<int, ProviderBreaks, string> OneWebhookMisread
    {
        get
        {
            var data = new TheoryData<int, ProviderBreaks, string>();
            for (var webhook = 1; webhook <= WebhooksRead.Length; webhook++)
            {
                data.Add(webhook, ProviderBreaks.BillingOffReadsWebhooksUnreadable, "read Unreadable");
                data.Add(webhook, ProviderBreaks.BillingOffReadsWebhooksAsEvents,
                    "read an event about no subscription");
                data.Add(webhook, ProviderBreaks.BillingOffThrowsOnWebhooks,
                    "threw NotSupportedException: Billing is off.");
                data.Add(webhook, ProviderBreaks.BillingOffAnswersNoReading, "answered no reading");
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(OneWebhookMisread))]
    public async Task GivenABillingOffThatMisreadsOneWebhook_WhenTheWebhooksCheckRuns_ThenItFailsNamingThatWebhook(
        int webhook, ProviderBreaks breaks, string reading)
    {
        // Given: every other webhook reads Invalid, so the check fails only if it sends this one (FR-NB-02)
        var suite = With(breaks, onlyWebhook: webhook);

        // When
        var failure = await Record.ExceptionAsync(suite.EveryWebhookReadsInvalid);

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Equal($"{Rule}ReadWebhook with billing off to read Invalid from {WebhooksRead[webhook - 1]}, but it " +
                     $"{reading}.", failure.Message);
    }

    [Fact]
    public async Task GivenABillingOffThatMisreadsASeventhWebhook_WhenTheWebhooksCheckRuns_ThenItPasses()
    {
        // Given: the suite reads six webhooks
        var suite = With(ProviderBreaks.BillingOffReadsWebhooksUnreadable, onlyWebhook: WebhooksRead.Length + 1);

        // When
        var failure = await Record.ExceptionAsync(suite.EveryWebhookReadsInvalid);

        // Then
        Assert.True(failure is null, failure?.Message);
    }

    // Each wrong billing off, and the checks it must fail: the other check of the suite must pass against it.
    private static readonly Dictionary<Type, string[]> FailingChecks = new()
    {
        [typeof(BillingOffAnswersOkFixture)] = [Operations],
        [typeof(BillingOffRejectsFixture)] = [Operations],
        [typeof(BillingOffThrowsFixture)] = [Operations],
        [typeof(BillingOffReadsWebhooksUnreadableFixture)] = [Webhooks],
        [typeof(BillingOffReadsWebhooksAsEventsFixture)] = [Webhooks],
        [typeof(BillingOffThrowsOnWebhooksFixture)] = [Webhooks],
        [typeof(BillingOffAnswersNoReadingFixture)] = [Webhooks],
        // A billing off that is not registered has no check to pass
        [typeof(RegistersNoBillingOffFixture)] = [Operations, Webhooks],
        [typeof(BillingOffNeedsASettingFixture)] = [Operations, Webhooks],
        // The request is sent when the prices are asked for
        [typeof(BillingOffCallsItsApiFixture)] = [Operations],
        // The logging prohibition: the ids and keys are the operations', the bodies the webhooks'
        [typeof(LogsEveryIdReferenceAndKeyFixture)] = [Operations],
        [typeof(LogsWebhookBodiesFixture)] = [Webhooks]
    };

    public static TheoryData<string, string> WrongDoubleChecks => Pairs(FailingChecks.Keys);

    [Theory]
    [MemberData(nameof(WrongDoubleChecks))]
    public async Task GivenABillingOffBreakingOneRule_WhenEachCheckRuns_ThenOnlyTheChecksOfThatRuleFail(
        string fixture, string check)
    {
        // Given
        var fixtureType = FailingChecks.Keys.Single(type => type.Name == fixture);

        // When
        var failure = await RunAsync(typeof(BillingOffConformanceOver<>).MakeGenericType(fixtureType), check);

        // Then
        if (FailingChecks[fixtureType].Contains(check))
        {
            Assert.IsType<FailException>(failure);
            AssertShowsNoValue(failure.Message);
        }
        else
        {
            Assert.True(failure is null, $"{check} failed over {fixture}: {failure?.Message}");
        }
    }

    private static readonly Dictionary<string, Type> ConformingVariants = new()
    {
        ["the library's NullBillingProvider, in the suite as it ships"] = typeof(BillingOffConformance),
        ["the library's NullBillingProvider, in a test project's derivation"] = typeof(NullProviderBillingOffConformance),
        ["a billing off of another package's that keeps the rule"] = typeof(BillingOffConformanceOver<FakeFixture>),
        // What a provider breaks is nothing to its package's billing off
        ["the billing off of a package whose provider breaks a rule"] =
            typeof(BillingOffConformanceOver<ThrowsOnServerErrorFixture>),
        // A secret a package logs when its provider is registered is not read with billing off
        ["the billing off of a package whose provider logs its API key"] =
            typeof(BillingOffConformanceOver<LogsItsApiKeyWhenBuiltFixture>),
        ["a billing off that logs only the operation it was asked for"] =
            typeof(BillingOffConformanceOver<LogsWhatIsNotForbiddenFixture>)
    };

    public static TheoryData<string, string> ConformingVariantChecks
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var variant in ConformingVariants.Keys)
            {
                foreach (var check in Checks)
                {
                    data.Add(variant, check);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(ConformingVariantChecks))]
    public async Task GivenABillingOffKeepingTheRule_WhenACheckRuns_ThenItPasses(string variant, string check)
    {
        // When
        var failure = await RunAsync(ConformingVariants[variant], check);

        // Then
        Assert.True(failure is null, $"{check} failed over {variant}: {failure?.Message}");
    }

    [Fact]
    public async Task GivenABillingOff_WhenTheOperationsCheckRuns_ThenEveryOperationIsCalledOnceWithIdsOfTheCheck()
    {
        // Given: a billing off that keeps the rule, and whose lines the test reads
        var logs = new LogCapture();
        using var logging = LoggerFactory.Create(builder => builder.SetMinimumLevel(LogLevel.Trace).AddProvider(logs));
        var suite = new BillingOffConformanceWith(_ => new FakeBillingOffProvider(
            logging.CreateLogger<FakeBillingOffProvider>(), ProviderBreaks.LogsEveryIdReferenceAndKey));

        // When: the provider logs to the test, not to the check, so nothing it writes fails the check
        await suite.EveryOperationAnswersUnavailable();

        // Then: the nine operations, in the contract's order, each given sentinels of the one check (FR-LG-02)
        Assert.Equal(Enum.GetNames<ProviderOperations>(), logs.Lines
            .Where(line => line.Message.StartsWith("Billing is off: ", StringComparison.Ordinal))
            .Select(line => line.Message.Split(' ')[3]));
        var given = logs.Lines.Where(line => line.Message.StartsWith("Given ", StringComparison.Ordinal))
            .Select(line => line.Message["Given ".Length..]).ToList();
        var tag = given[0].Split('_')[2];
        Assert.Matches("^[0-9a-f]{8}$", tag);
        Assert.Equal(
        [
            "reference", "key", "checkout", "checkout", "key", "subscription", "key", "subscription", "key",
            "subscription", "key", "subscription", "customer"
        ], given.Select(value => value.Split('_')[1]));
        Assert.All(given, value => Assert.Matches($"^kit_[a-z]+_{tag}_[0-9]+$", value));
        Assert.Equal(given.Count, given.Distinct().Count());
    }

    [Fact]
    public async Task GivenABillingOff_WhenTheOperationsCheckRuns_ThenTheCheckoutIsASubscriptionToTheCatalogPlan()
    {
        // Given
        FakeBillingOffProvider? off = null;
        var suite = new BillingOffConformanceWith(services => off = BillingOff(services, ProviderBreaks.Nothing));

        // When
        await suite.EveryOperationAnswersUnavailable();

        // Then: one checkout, for one seat of the catalog plan, monthly and hosted, with a reference of the check
        var checkout = Assert.Single(off!.Checkouts);
        Assert.Equal(
            (CheckoutKinds.Subscription, "kit-plan", BillingCycles.Monthly, 1, CheckoutStyles.Hosted),
            (checkout.Kind, checkout.Code, checkout.Cycle, checkout.Quantity, checkout.Style));
        Assert.Matches("^kit_reference_[0-9a-f]{8}_[0-9]+$", checkout.Reference);
        Assert.Empty(off.Webhooks);
    }

    [Fact]
    public async Task GivenABillingOff_WhenTheWebhooksCheckRuns_ThenItIsGivenSixWebhooksAtTheKitsTime()
    {
        // Given
        FakeBillingOffProvider? off = null;
        var suite = new BillingOffConformanceWith(services => off = BillingOff(services, ProviderBreaks.Nothing));

        // When
        await suite.EveryWebhookReadsInvalid();

        // Then: no header, then a signature header, each with the three bodies, all read at the check's clock (NFR-02)
        var webhooks = off!.Webhooks;
        Assert.Equal(WebhooksRead.Length, webhooks.Count);
        Assert.All(webhooks, webhook => Assert.Equal(CheckLifecycle.KitNow, webhook.Now));
        Assert.All(webhooks.Take(3), webhook => Assert.Empty(webhook.Headers));
        Assert.All(webhooks.Skip(3), webhook =>
        {
            var (name, value) = Assert.Single(webhook.Headers);
            Assert.Equal("Kit-Signature", name);
            Assert.Matches($"^t={CheckLifecycle.KitNow.ToUnixTimeSeconds()},v1=kit_signature_[0-9a-f]{{8}}_[0-9]+$",
                value);
        });
        foreach (var bodies in new[] { webhooks.Take(3), webhooks.Skip(3) }
                     .Select(sent => sent.Select(webhook => webhook.Body).ToList()))
        {
            Assert.Equal("", bodies[0]);
            Assert.Matches("^\\{\"id\":\"kit_event_[0-9a-f]{8}_[0-9]+\",\"type\":\"subscription.updated\"\\}$",
                bodies[1]);
            Assert.Equal("kit: not a webhook {", bodies[2]);
        }

        Assert.Empty(off.Checkouts);
    }

    [Fact]
    public async Task GivenTwoChecks_WhenTheyRun_ThenEachRegistersABillingOffOfItsOwnAndMakesItsOwnValues()
    {
        // Given
        var registered = new List<FakeBillingOffProvider>();
        var suite = new BillingOffConformanceWith(services =>
        {
            registered.Add(BillingOff(services, ProviderBreaks.Nothing));
            return registered[^1];
        });

        // When
        await suite.EveryOperationAnswersUnavailable();
        await suite.EveryOperationAnswersUnavailable();

        // Then: nothing is shared between two checks (NFR-01)
        Assert.Equal(2, registered.Count);
        Assert.NotSame(registered[0], registered[1]);
        var references = registered.Select(off => Assert.Single(off.Checkouts).Reference).ToList();
        Assert.NotEqual(references[0].Split('_')[2], references[1].Split('_')[2]);
    }

    [Fact]
    public void GivenTheBillingOffSuite_WhenItIsLookedAt_ThenItIsConcreteAndNeedsNoFixture()
    {
        // When
        var suite = typeof(BillingOffConformance);

        // Then: FR-NB-03, a class a test project derives with nothing to supply, in the Unit category like every suite
        Assert.True(suite is { IsPublic: true, IsAbstract: false, IsGenericType: false, IsSealed: false });
        Assert.NotNull(suite.GetConstructor(Type.EmptyTypes));
        var trait = Assert.Single(suite.GetCustomAttributes(typeof(TraitAttribute), true).Cast<TraitAttribute>());
        Assert.Equal(("Category", "Unit"), (trait.Name, trait.Value));
    }

    [Fact]
    public void GivenTheBillingOffSuite_WhenItsChecksAreListed_ThenThereIsOneForTheOperationsAndOneForTheWebhooks()
    {
        // When / Then: FR-NB-01 and FR-NB-02
        Assert.Equal([Operations, Webhooks], Checks);
    }

    // A failure never shows a value the kit made.
    private static void AssertShowsNoValue(string failure)
    {
        Assert.DoesNotMatch("kit_[a-z]+_[0-9a-f]{8}", failure);
        Assert.DoesNotContain("not a webhook", failure);
    }

    private static string OkValue(ProviderOperations operation) => operation switch
    {
        ProviderOperations.CreateCheckout => "a CheckoutSession",
        ProviderOperations.GetCheckoutState => "a CheckoutStatus",
        ProviderOperations.CancelCheckout => "a CheckoutCancellation",
        ProviderOperations.GetSubscriptionState => "NotCanceled",
        ProviderOperations.CreatePortalSession => "a Uri",
        ProviderOperations.GetPrices => "a list",
        _ => "true"
    };

    private static List<string> Checks => typeof(BillingOffConformance).GetMethods()
        .Where(method => method.GetCustomAttributes(typeof(FactAttribute), true).Length > 0)
        .Select(method => method.Name).Order(StringComparer.Ordinal).ToList();

    private static TheoryData<string, string> Pairs(IEnumerable<Type> fixtures)
    {
        var data = new TheoryData<string, string>();
        foreach (var fixture in fixtures)
        {
            foreach (var check in Checks)
            {
                data.Add(fixture.Name, check);
            }
        }

        return data;
    }

    private static async Task<Exception?> RunAsync(Type suiteType, string check)
    {
        var suite = Activator.CreateInstance(suiteType)!;
        return await Record.ExceptionAsync(() => (Task)suiteType.GetMethod(check)!.Invoke(suite, null)!);
    }

    private static BillingOffConformanceOver<TFixture> Over<TFixture>() where TFixture : FakeFixture, new() => new();

    // The suite against a billing off that breaks one rule in one operation, or in the reading of one webhook, and
    // keeps billing off's everywhere else.
    private static BillingOffConformanceWith With(ProviderBreaks breaks, ProviderOperations? only = null,
        int? onlyWebhook = null) => new(services => BillingOff(services, breaks, only, onlyWebhook));

    // A billing off that logs into the check's own services, as an app's does.
    private static FakeBillingOffProvider BillingOff(IServiceProvider services, ProviderBreaks breaks,
        ProviderOperations? only = null, int? onlyWebhook = null) => new(
        services.GetRequiredService<ILogger<FakeBillingOffProvider>>(), breaks, only, onlyWebhook);
}
