using System.Diagnostics;
using ArturRios.Billing.Testing.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit.Sdk;

namespace ArturRios.Billing.Testing.Tests.Suites;

[Trait("Category", "Unit")]
public class ProviderDriverTests
{
    private static readonly (ProviderAnswer Answer, string Text)[] AnswerCases =
    [
        (Answer(BillingResult<bool>.Ok(true)), "Ok with true"),
        (Answer(BillingResult<bool>.Ok(false)), "Ok with false"),
        (Answer(BillingResult<Uri>.Ok(null!)), "Ok with no value"),
        (Answer(BillingResult<SubscriptionCancellationStates>.Ok(SubscriptionCancellationStates.Canceled)), "Ok with Canceled"),
        (Answer(BillingResult<IReadOnlyList<Price>>.Ok([])), "Ok with a list"),
        (Answer(BillingResult<Uri>.Ok(new Uri("https://portal.fake.invalid/secret-session"))), "Ok with a Uri"),
        (Answer(BillingResult<CheckoutSession>.Ok(CheckoutSession.Hosted("cs_1", new Uri("https://checkout.fake.invalid/cs_1")))), "Ok with a CheckoutSession"),
        (Answer(BillingResult<bool>.Rejected("provider_said_no")), "Rejected with provider_said_no"),
        (Answer(BillingResult<bool>.Rejected(null)), "Rejected with no error code"),
        (Answer(BillingResult<bool>.Unavailable()), "Unavailable")
    ];

    public static TheoryData<int> AnswerCaseNumbers => [.. Enumerable.Range(0, AnswerCases.Length)];

    [Theory]
    [MemberData(nameof(AnswerCaseNumbers))]
    public void GivenAnAnswer_WhenItIsReported_ThenItReadsAsItsOutcomeAndNeverShowsWhatItsValueHolds(int number)
    {
        // Given
        var (answer, text) = AnswerCases[number];

        // When
        var reported = answer.ToString();

        // Then
        Assert.Equal(text, reported);
    }

    private static readonly (StubAnswer Answer, string Text)[] StubAnswerCases =
    [
        (StubAnswer.Ok(), "answers Ok"),
        (StubAnswer.ClientError("kit_refused"), "answers a client error with kit_refused"),
        (StubAnswer.ServerError(), "answers a server error"),
        (StubAnswer.Timeout(), "times out"),
        (StubAnswer.NetworkFailure(), "fails at the network"),
        (StubAnswer.NotWhatWasAsked(), "answers something that is not what was asked"),
        (StubAnswer.Status("open"), "reports the status 'open'"),
        (StubAnswer.Status("open", expiresAt: new DateTimeOffset(2026, 1, 16, 11, 0, 0, TimeSpan.Zero)),
            "reports the status 'open'")
    ];

    public static TheoryData<int> StubAnswerCaseNumbers => [.. Enumerable.Range(0, StubAnswerCases.Length)];

    [Theory]
    [MemberData(nameof(StubAnswerCaseNumbers))]
    public void GivenAStubAnswer_WhenItIsDescribed_ThenItSaysWhatTheStubDoes(int number)
    {
        // Given
        var (answer, text) = StubAnswerCases[number];

        // When
        var described = ProviderDriver.Described(answer);

        // Then
        Assert.Equal(text, described);
    }

    private static readonly ProviderSubscription PastDue = new()
    {
        Id = "sub_secret_id",
        State = SubscriptionStates.PastDue,
        RawStatus = "past_due",
        Quantity = 1
    };

    private static readonly (WebhookReading? Reading, string Text)[] ReadingCases =
    [
        (WebhookReading.Invalid.Instance, "Invalid"),
        (WebhookReading.Unreadable.Instance, "Unreadable"),
        (new WebhookReading.Event(new BillingProviderEvent("evt_1", "subscription.updated", ConformanceSuite<FakeFixture>.KitNow, PastDue)),
            "a subscription in the state PastDue with the raw status 'past_due'"),
        (new WebhookReading.Event(new BillingProviderEvent("evt_2", "invoice.paid", ConformanceSuite<FakeFixture>.KitNow)),
            "an event about no subscription"),
        (new WebhookReading.Event(new BillingProviderEvent("evt_3", "purchase.completed", ConformanceSuite<FakeFixture>.KitNow,
                purchase: new ProviderPurchase { Id = "pur_secret_id", Quantity = 1, Amount = 4990, CurrencyCode = "BRL" })),
            "an event about a purchase"),
        (null, "no reading")
    ];

    public static TheoryData<int> ReadingCaseNumbers => [.. Enumerable.Range(0, ReadingCases.Length)];

    [Theory]
    [MemberData(nameof(ReadingCaseNumbers))]
    public void GivenAWebhookReading_WhenItIsDescribed_ThenItSaysWhatWasReadAndNeverTheSubscriptionsId(int number)
    {
        // Given
        var (reading, text) = ReadingCases[number];

        // When
        var described = ProviderDriver.Described(reading);

        // Then
        Assert.Equal(text, described);
    }

    [Fact]
    public async Task GivenACheck_WhenTheDriverMakesAnEvent_ThenItIsAboutASubscriptionToTheCatalogPlanAtTheChecksTime()
    {
        // Given
        await using var services = new ServiceCollection().BuildServiceProvider();
        var driver = new ProviderDriver(Check(new FakeFixture(), services));

        // When
        var sent = driver.SubscriptionEvent("active");

        // Then: monthly, with ids of its own, not scheduled to cancel
        Assert.Equal(new StubSubscriptionEvent("kit_event_abcdef12_1", "kit_subscription_abcdef12_2", "active",
            ConformanceSuite<FakeFixture>.KitNow)
        { PlanCode = "kit-plan", Cycle = BillingCycles.Monthly }, sent);
        Assert.Null(sent.CancelsAt);
    }

    [Fact]
    public async Task GivenAnEventTheStubBuilds_WhenTheDriverSignsAndReadsIt_ThenTheProviderReadsItAtTheChecksTime()
    {
        // Given
        await using var services = new ServiceCollection().BuildServiceProvider();
        var driver = new ProviderDriver(Check(new FakeFixture(), services));
        var sent = driver.SubscriptionEvent("trialing") with { PlanCode = "kit-plan", Cycle = BillingCycles.Yearly };

        // When
        var reading = driver.ReadSigned(sent, "for a signed subscription event");

        // Then
        var read = Assert.IsType<WebhookReading.Event>(reading).BillingEvent;
        Assert.Equal((sent.EventId, "subscription.updated", sent.OccurredAt), (read.EventId, read.EventType, read.OccurredAt));
        Assert.Equal(new ProviderSubscription
        {
            Id = sent.SubscriptionId,
            State = SubscriptionStates.Trialing,
            RawStatus = "trialing",
            PlanCode = "kit-plan",
            Cycle = BillingCycles.Yearly,
            Quantity = 1
        }, read.Subscription);
    }

    [Fact]
    public async Task GivenACheck_WhenTheDriverMakesAPurchaseEvent_ThenItIsAboutTheCatalogProductAtTheChecksTime()
    {
        // Given
        await using var services = new ServiceCollection().BuildServiceProvider();
        var driver = new ProviderDriver(Check(new FakeFixture(), services));

        // When
        var sent = driver.PurchaseEvent();

        // Then: with ids of its own
        Assert.Equal(new StubPurchaseEvent("kit_event_abcdef12_1", "kit_purchase_abcdef12_2", "kit-product",
            ConformanceSuite<FakeFixture>.KitNow), sent);
    }

    [Theory]
    [InlineData("kit-plan:price_month:price_year,kit-product:price_once", "kit-product")]
    [InlineData("kit-plan:price_month:price_year", null)]
    public async Task GivenAPurchaseEventTheStubBuilds_WhenTheDriverSignsAndReadsIt_ThenTheProviderReadsThePurchase(
        string plans, string? productCode)
    {
        // Given
        await using var services = new ServiceCollection().BuildServiceProvider();
        var driver = new ProviderDriver(Check(new FakeFixture(), services, plans));
        var sent = driver.PurchaseEvent();

        // When
        var reading = driver.ReadSigned(sent, "for a signed purchase event");

        // Then: about the product its price maps to, and no subscription
        var read = Assert.IsType<WebhookReading.Event>(reading).BillingEvent;
        Assert.Equal((sent.EventId, "purchase.completed", sent.OccurredAt), (read.EventId, read.EventType, read.OccurredAt));
        Assert.Null(read.Subscription);
        Assert.Equal(new ProviderPurchase
        {
            Id = sent.PurchaseId,
            ProductCode = productCode,
            Quantity = 1,
            Amount = 4990,
            CurrencyCode = "BRL"
        }, read.Purchase);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(-300, true)]
    [InlineData(300, true)]
    [InlineData(-301, false)]
    [InlineData(301, false)]
    public async Task GivenABodySignedAtAnotherTimeThanNow_WhenTheDriverReadsItAtNow_ThenTheFakeProviderTakesItWithinFiveMinutes(
        int secondsFromNow, bool authentic)
    {
        // Given
        await using var services = new ServiceCollection().BuildServiceProvider();
        var driver = new ProviderDriver(Check(new FakeFixture(), services));

        // When
        var read = driver.ReadSigned(EventBody, "for a body signed at another time", driver.Now.AddSeconds(secondsFromNow));

        // Then
        Assert.Equal(authentic, read is WebhookReading.Event);
        Assert.Equal(!authentic, read is WebhookReading.Invalid);
    }

    [Theory]
    [InlineData("Fake-Signature")]
    [InlineData("fake-signature")]
    [InlineData("FAKE-SIGNATURE")]
    [InlineData("fAkE-sIgNaTuRe")]
    public async Task GivenTheSignatureHeaderUnderAnyCaseOfItsName_WhenTheDriverReadsTheWebhook_ThenTheFakeProviderFindsIt(
        string name)
    {
        // Given: a dictionary that matches names exactly, as a host may pass one
        await using var services = new ServiceCollection().BuildServiceProvider();
        var fixture = new FakeFixture();
        var driver = new ProviderDriver(Check(fixture, services));
        var headers = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [name] = fixture.Signer.Sign(EventBody, driver.Now)[FakeSigner.HeaderName]
        };

        // When
        var read = driver.Read(headers, EventBody, driver.Now, "for a header under another case");

        // Then
        Assert.IsType<WebhookReading.Event>(read);
    }

    [Fact]
    public async Task GivenTheStubsMalformedBody_WhenTheDriverSignsAndReadsIt_ThenTheFakeProviderReadsItUnreadable()
    {
        // Given
        await using var services = new ServiceCollection().BuildServiceProvider();
        var fixture = new FakeFixture();
        var driver = new ProviderDriver(Check(fixture, services));

        // When
        var read = driver.ReadSigned(fixture.Stub.MalformedEventBody(), "for the stub's malformed body");

        // Then
        Assert.IsType<WebhookReading.Unreadable>(read);
        Assert.Empty(fixture.Stub.Calls);
    }

    public static TheoryData<string, string> BodiesThatAreNoEvent => new()
    {
        { "a body that is not what the fake provider sends", "not json" },
        { "an event with no id", "{\"Type\":\"subscription.updated\",\"Created\":1}" },
        { "an event with no type", "{\"Id\":\"evt_1\",\"Created\":1}" },
        { "an event whose purchase has no id", "{\"Id\":\"evt_1\",\"Type\":\"purchase.completed\",\"Created\":1,\"Purchase\":{\"Price\":\"price_once\",\"Quantity\":1,\"Amount\":4990,\"Currency\":\"BRL\"}}" },
        { "an event about a subscription and a purchase", "{\"Id\":\"evt_1\",\"Type\":\"purchase.completed\",\"Created\":1,\"Subscription\":{\"Id\":\"sub_1\",\"Status\":\"active\",\"Price\":\"price_month\",\"Quantity\":1},\"Purchase\":{\"Id\":\"pur_1\",\"Price\":\"price_once\",\"Quantity\":1,\"Amount\":4990,\"Currency\":\"BRL\"}}" },
        { "an event whose subscription has no id", "{\"Id\":\"evt_1\",\"Type\":\"subscription.updated\",\"Created\":1,\"Subscription\":{\"Status\":\"active\",\"Price\":\"price_month\",\"Quantity\":1}}" }
    };

    [Theory]
    [MemberData(nameof(BodiesThatAreNoEvent))]
    public async Task GivenASignedBodyThatIsNoEvent_WhenTheDriverReadsIt_ThenTheFakeProviderReadsItUnreadable(
        string what, string body)
    {
        // Given
        await using var services = new ServiceCollection().BuildServiceProvider();
        var driver = new ProviderDriver(Check(new FakeFixture(), services));

        // When
        var read = driver.ReadSigned(body, $"for {what}");

        // Then
        Assert.IsType<WebhookReading.Unreadable>(read);
    }

    [Fact]
    public async Task GivenASignedEventAboutNoSubscription_WhenTheDriverReadsIt_ThenItIsAnEventWithNone()
    {
        // Given
        await using var services = new ServiceCollection().BuildServiceProvider();
        var driver = new ProviderDriver(Check(new FakeFixture(), services));

        // When
        var read = driver.ReadSigned("{\"Id\":\"evt_1\",\"Type\":\"invoice.paid\",\"Created\":1768478400}",
            "for a signed event about no subscription");

        // Then
        Assert.Null(Assert.IsType<WebhookReading.Event>(read).BillingEvent.Subscription);
    }

    public static TheoryData<string, Func<FakeFixture, IReadOnlyDictionary<string, string>>> HeadersThatDoNotVerify =>
        new()
        {
            { "no signature header", _ => new Dictionary<string, string>() },
            { "a signature header that is not the fake provider's", _ => new Dictionary<string, string> { [FakeSigner.HeaderName] = "v1=00" } },
            { "a signing time that is no number", _ => new Dictionary<string, string> { [FakeSigner.HeaderName] = "t=now,v1=00" } },
            { "a signature under another secret", _ => new FakeSigner("whsec_another").Sign(EventBody, ConformanceSuite<FakeFixture>.KitNow) },
            { "the signature of another body", fixture => fixture.Signer.Sign("another body", ConformanceSuite<FakeFixture>.KitNow) },
            { "a signature a second older than the fake provider takes", fixture => fixture.Signer.Sign(EventBody, ConformanceSuite<FakeFixture>.KitNow - FakeBillingProvider.WebhookTolerance - TimeSpan.FromSeconds(1)) }
        };

    [Theory]
    [MemberData(nameof(HeadersThatDoNotVerify))]
    public async Task GivenHeadersThatDoNotVerify_WhenTheDriverReadsTheWebhook_ThenTheFakeProviderReadsItInvalid(
        string what, Func<FakeFixture, IReadOnlyDictionary<string, string>> headers)
    {
        // Given
        await using var services = new ServiceCollection().BuildServiceProvider();
        var fixture = new FakeFixture();
        var driver = new ProviderDriver(Check(fixture, services));

        // When
        var read = driver.Read(headers(fixture), EventBody, ConformanceSuite<FakeFixture>.KitNow, $"with {what}");

        // Then
        Assert.IsType<WebhookReading.Invalid>(read);
    }

    [Fact]
    public async Task GivenAProviderWithNoWebhookSecret_WhenTheDriverReadsASignedEvent_ThenItIsInvalid()
    {
        // Given
        await using var services = new ServiceCollection().BuildServiceProvider();
        var fixture = new FakeFixture();
        var driver = new ProviderDriver(Check(fixture, services, withSecret: false));

        // When
        var read = driver.ReadSigned(driver.SubscriptionEvent("active"), "for a signed subscription event");

        // Then
        Assert.IsType<WebhookReading.Invalid>(read);
    }

    [Fact]
    public async Task GivenAProviderThatThrowsReadingAWebhook_WhenTheDriverReadsIt_ThenTheCheckFailsNamingCoreBr01AndReadWebhook()
    {
        // Given
        await using var services = new ServiceCollection().BuildServiceProvider();
        var driver = new ProviderDriver(Check(new FakeFixture(), services,
            breaks: ProviderBreaks.ThrowsOnUndocumentedStatuses));

        // When
        var failure = Record.Exception(() =>
            driver.ReadSigned(driver.SubscriptionEvent("mystery"), "for a signed subscription event"));

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Equal("Core BR-01 (billing result): expected ReadWebhook to answer a reading for a signed subscription " +
                     "event, but it threw InvalidOperationException: The fake provider does not know this " +
                     "subscription status..", failure.Message);
    }

    private static readonly (string What, string Answer, Func<ProviderDriver, Task<ProviderAnswer>> Call)[]
        SubscriptionCalls =
        [
            ("a plan change to the catalog plan", "Ok with true",
                driver => driver.ChangePlanAsync("kit-plan", BillingCycles.Yearly, "when the stub answers Ok")),
            ("a plan change to a code of the check's own", "Rejected with billing.unknown_plan",
                driver => driver.ChangePlanAsync("kit_plan_of_the_check", BillingCycles.Monthly, "when asked for an unmapped plan")),
            ("a quantity change to two seats", "Ok with true",
                driver => driver.ChangeQuantityAsync(2, "when the stub answers Ok")),
            ("a quantity change to no seat", "Rejected with billing.quantity_invalid",
                driver => driver.ChangeQuantityAsync(0, "when asked for a quantity of 0")),
            ("a quantity change to a negative number of seats", "Rejected with billing.quantity_invalid",
                driver => driver.ChangeQuantityAsync(-1, "when asked for a quantity of -1")),
            ("a cancellation at the end of the period", "Ok with true",
                driver => driver.CancelSubscriptionAsync(SubscriptionCancellationTimings.AtPeriodEnd, "when the stub answers Ok"))
        ];

    public static TheoryData<int> SubscriptionCallNumbers => [.. Enumerable.Range(0, SubscriptionCalls.Length)];

    [Theory]
    [MemberData(nameof(SubscriptionCallNumbers))]
    public async Task GivenASubscriptionCallOfTheChecksOwn_WhenTheDriverMakesIt_ThenTheProvidersAnswerIsItsAnswer(
        int number)
    {
        // Given
        var (what, answer, call) = SubscriptionCalls[number];
        await using var services = new ServiceCollection().BuildServiceProvider();
        var driver = new ProviderDriver(Check(new FakeFixture(), services));

        // When
        var answered = await call(driver);

        // Then
        Assert.True(answer == answered.ToString(), $"{what} was answered {answered}");
    }

    [Fact]
    public async Task GivenACancellationAtThePeriodsEnd_WhenTheDriverAsksForIt_ThenTheStubSeesThatTimingAndAKeyOfItsOwn()
    {
        // Given
        await using var services = new ServiceCollection().BuildServiceProvider();
        var fixture = new FakeFixture();
        var driver = new ProviderDriver(Check(fixture, services));

        // When
        await driver.CancelSubscriptionAsync(SubscriptionCancellationTimings.AtPeriodEnd, "when the stub answers Ok");

        // Then
        var call = Assert.Single(fixture.Stub.Calls);
        Assert.Equal((ProviderOperations.CancelSubscription, SubscriptionCancellationTimings.AtPeriodEnd,
            "kit_key_abcdef12_2"), (call.Operation, call.CancellationTiming, call.IdempotencyKey));
    }

    [Fact]
    public async Task GivenACheck_WhenTheDriverMakesValues_ThenEachIsUniqueAndCarriesTheChecksPrefix()
    {
        // Given
        await using var services = new ServiceCollection().BuildServiceProvider();
        var driver = new ProviderDriver(Check(new FakeFixture(), services));

        // When
        var (first, second, code) = (driver.Next("key"), driver.Next("key"), driver.ErrorCode);

        // Then
        Assert.Equal("kit_key_abcdef12_1", first);
        Assert.Equal("kit_key_abcdef12_2", second);
        Assert.Equal("kit_refused_abcdef12", code);
    }

    [Theory]
    [InlineData(typeof(FakeFixture), CheckoutStyles.Hosted)]
    [InlineData(typeof(EmbeddedOnlyFixture), CheckoutStyles.Embedded)]
    [InlineData(typeof(BothStylesFixture), CheckoutStyles.Hosted)]
    public async Task GivenADeclaration_WhenTheDriverOpensCheckouts_ThenItUsesADeclaredStyleHostedFirst(Type fixture,
        CheckoutStyles style)
    {
        // Given
        await using var services = new ServiceCollection().BuildServiceProvider();

        // When
        var driver = new ProviderDriver(Check((FakeFixture)Activator.CreateInstance(fixture)!, services));

        // Then
        Assert.Equal(style, driver.Style);
    }

    [Fact]
    public async Task GivenACheck_WhenTheDriverMakesCheckouts_ThenEachIsASubscriptionToTheCatalogPlanWithItsOwnReference()
    {
        // Given
        await using var services = new ServiceCollection().BuildServiceProvider();
        var driver = new ProviderDriver(Check(new FakeFixture(), services));

        // When
        var (first, embedded) = (driver.Subscription(), driver.Subscription(CheckoutStyles.Embedded));

        // Then: monthly, for one seat, in the declared style unless another is asked, and nothing else set
        Assert.Equal(CheckoutRequest.ForSubscription("kit-plan", BillingCycles.Monthly, "kit_reference_abcdef12_1",
            CheckoutStyles.Hosted), first);
        Assert.Equal(CheckoutRequest.ForSubscription("kit-plan", BillingCycles.Monthly, "kit_reference_abcdef12_2",
            CheckoutStyles.Embedded), embedded);
    }

    [Fact]
    public async Task GivenACodeOfTheChecksOwnRefusedAsUnknown_WhenTheDriverOpensTheCheckout_ThenTheRefusalIsItsAnswer()
    {
        // Given
        await using var services = new ServiceCollection().BuildServiceProvider();
        var driver = new ProviderDriver(Check(new FakeFixture(), services));

        // When
        var answer = await driver.OpenAsync(driver.Subscription() with { Code = driver.Next("plan") },
            "when asked for a plan code that is not in the plan map");

        // Then
        Assert.Equal("Rejected with billing.unknown_plan", answer.ToString());
    }

    [Fact]
    public async Task GivenTheCatalogPlanRefusedAsUnknown_WhenTheDriverOpensTheCheckout_ThenTheCheckFailsNamingTheCatalogCode()
    {
        // Given
        await using var services = new ServiceCollection().BuildServiceProvider();
        var driver = new ProviderDriver(Check(new FakeFixture(), services, "another-plan:price_month:price_year"));

        // When
        var failure = await Record.ExceptionAsync(() =>
            driver.OpenAsync(driver.Subscription(), "when the stub answers Ok"));

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Contains("Kit FR-PL-08", failure.Message);
        Assert.Contains("'kit-plan'", failure.Message);
    }

    [Fact]
    public async Task GivenACheck_WhenTheDriverMakesAPurchaseCheckout_ThenItIsForOneUnitOfTheCatalogProductWithItsOwnReference()
    {
        // Given
        await using var services = new ServiceCollection().BuildServiceProvider();
        var driver = new ProviderDriver(Check(new FakeFixture(), services));

        // When
        var (first, embedded) = (driver.Purchase(), driver.Purchase(CheckoutStyles.Embedded));

        // Then: in the declared style unless another is asked, and nothing else set
        Assert.Equal(CheckoutRequest.ForPurchase("kit-product", "kit_reference_abcdef12_1", CheckoutStyles.Hosted),
            first);
        Assert.Equal(CheckoutRequest.ForPurchase("kit-product", "kit_reference_abcdef12_2", CheckoutStyles.Embedded),
            embedded);
    }

    [Fact]
    public async Task GivenTheCatalogProductRefusedAsUnknown_WhenTheDriverOpensTheCheckout_ThenTheCheckFailsNamingTheCatalogCode()
    {
        // Given: settings that map the catalog plan and not the catalog product
        await using var services = new ServiceCollection().BuildServiceProvider();
        var driver = new ProviderDriver(Check(new FakeFixture(), services));

        // When
        var failure = await Record.ExceptionAsync(() => driver.OpenAsync(driver.Purchase(), "when the stub answers Ok"));

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Contains("Kit FR-PL-08", failure.Message);
        Assert.Contains("'kit-product'", failure.Message);
    }

    [Fact]
    public async Task GivenAProductCodeOfTheChecksOwnRefusedAsUnknown_WhenTheDriverOpensTheCheckout_ThenTheRefusalIsItsAnswer()
    {
        // Given
        await using var services = new ServiceCollection().BuildServiceProvider();
        var driver = new ProviderDriver(Check(new FakeFixture(), services, MappedCatalog));

        // When
        var answer = await driver.OpenAsync(driver.Purchase() with { Code = driver.Next("product") },
            "when asked for a product code that is not in the plan map");

        // Then
        Assert.Equal("Rejected with billing.unknown_product", answer.ToString());
    }

    public static TheoryData<string, ReferenceProofOptions?> ProofOptionsOfACheck => new()
    {
        { "the library's defaults", null },
        { "an app's own", AppOptions }
    };

    [Theory]
    [MemberData(nameof(ProofOptionsOfACheck))]
    public async Task GivenAReference_WhenTheDriverProvesIt_ThenTheProofIsTheLibrarysUnderTheFixturesSecretAndTheChecksLabel(
        string what, ReferenceProofOptions? proofOptions)
    {
        // Given
        await using var services = new ServiceCollection().BuildServiceProvider();
        var fixture = new FakeFixture();
        var driver = new ProviderDriver(Check(fixture, services, proofOptions: proofOptions));

        // When
        var proof = driver.Proof("order-77");

        // Then
        Assert.True(proof == ReferenceProof.Sign("order-77", fixture.WebhookSecret, proofOptions), what);
        Assert.Equal(proofOptions is null, ReferenceProof.Verifies("order-77", proof, fixture.WebhookSecret));
    }

    [Theory]
    [MemberData(nameof(ProofOptionsOfACheck))]
    public async Task GivenACheckoutTheDriverOpens_WhenTheStubRecordsIt_ThenTheCallCarriesItsReferenceAndAProofThatVerifies(
        string what, ReferenceProofOptions? proofOptions)
    {
        // Given
        await using var services = new ServiceCollection().BuildServiceProvider();
        var fixture = new FakeFixture();
        var driver = new ProviderDriver(Check(fixture, services, MappedCatalog, proofOptions: proofOptions));

        // When: a subscription checkout, then a one-off purchase checkout
        var requests = new[] { driver.Subscription(), driver.Purchase() };
        foreach (var request in requests)
        {
            await driver.OpenAsync(request, "when the stub answers Ok");
        }

        // Then: the stub found each under the field names it was told
        Assert.Equal(requests.Select(request => request.Reference), fixture.Stub.Calls.Select(call => call.Reference));
        Assert.All(fixture.Stub.Calls, call => Assert.True(
            ReferenceProof.Verifies(call.Reference, call.Proof, fixture.WebhookSecret, proofOptions), what));
    }

    [Fact]
    public async Task GivenAStubThatGoesByOtherFieldNamesThanItsProvider_WhenACheckoutIsOpened_ThenItSeesNeitherReferenceNorProof()
    {
        // Given: a provider registered with an app's own options, and a stub left with the library's defaults
        await using var services = new ServiceCollection().BuildServiceProvider();
        var fixture = new FakeFixture();
        var driver = new ProviderDriver(Check(fixture, services, proofOptions: AppOptions));
        fixture.FakeStub.ProofOptions = ReferenceProofOptions.Default;

        // When
        await driver.OpenAsync(driver.Subscription(), "when the stub answers Ok");

        // Then
        var call = Assert.Single(fixture.Stub.Calls);
        Assert.Null(call.Reference);
        Assert.Null(call.Proof);
    }

    [Fact]
    public async Task GivenAProviderWithNoWebhookSecret_WhenTheDriverOpensACheckout_ThenTheStubSeesNeitherReferenceNorProof()
    {
        // Given: nothing to make a proof with
        await using var services = new ServiceCollection().BuildServiceProvider();
        var fixture = new FakeFixture();
        var driver = new ProviderDriver(Check(fixture, services, withSecret: false));

        // When
        var answer = await driver.OpenAsync(driver.Subscription(), "when the stub answers Ok");

        // Then
        Assert.Equal("Ok with a CheckoutSession", answer.ToString());
        var call = Assert.Single(fixture.Stub.Calls);
        Assert.Null(call.Reference);
        Assert.Null(call.Proof);
    }

    public static TheoryData<string, ReferenceProofOptions?, bool, bool> ReferencesAnEventCarries => new()
    {
        { "its valid proof", null, true, true },
        { "its valid proof, under an app's own options", AppOptions, true, true },
        { "no proof", null, false, false },
        { "no proof, under an app's own options", AppOptions, false, false }
    };

    [Theory]
    [MemberData(nameof(ReferencesAnEventCarries))]
    public async Task GivenEventsCarryingAReference_WhenTheDriverSignsAndReadsThem_ThenTheFakeProviderReportsItOnlyWithItsProof(
        string what, ReferenceProofOptions? proofOptions, bool proven, bool reported)
    {
        // Given
        await using var services = new ServiceCollection().BuildServiceProvider();
        var driver = new ProviderDriver(Check(new FakeFixture(), services, MappedCatalog, proofOptions: proofOptions));
        var proof = proven ? driver.Proof("order-77") : null;

        // When: a subscription event, then a purchase event
        var subscription = driver.ReadSigned(driver.SubscriptionEvent("active") with { Reference = "order-77", Proof = proof },
            "for a signed subscription event");
        var purchase = driver.ReadSigned(driver.PurchaseEvent() with { Reference = "order-77", Proof = proof },
            "for a signed purchase event");

        // Then
        var expected = reported ? "order-77" : null;
        Assert.True(expected == Assert.IsType<WebhookReading.Event>(subscription).BillingEvent.Subscription!.Reference, what);
        Assert.True(expected == Assert.IsType<WebhookReading.Event>(purchase).BillingEvent.Purchase!.Reference, what);
    }

    [Fact]
    public async Task GivenAnEventCarryingAProofAndNoReference_WhenTheDriverSignsAndReadsIt_ThenTheFakeProviderReportsNone()
    {
        // Given
        await using var services = new ServiceCollection().BuildServiceProvider();
        var driver = new ProviderDriver(Check(new FakeFixture(), services));

        // When
        var read = driver.ReadSigned(driver.SubscriptionEvent("active") with { Proof = driver.Proof("order-77") },
            "for a signed subscription event");

        // Then
        Assert.Null(Assert.IsType<WebhookReading.Event>(read).BillingEvent.Subscription!.Reference);
    }

    [Fact]
    public async Task GivenAStubCallBeforeAMark_WhenTheCallsSinceAreRead_ThenOnlyTheLaterOnesAreListed()
    {
        // Given
        await using var services = new ServiceCollection().BuildServiceProvider();
        var fixture = new FakeFixture();
        var driver = new ProviderDriver(Check(fixture, services));
        await driver.RunAsync(ProviderOperations.GetPrices, StubAnswer.Ok());
        var mark = fixture.Stub.Calls.Count;

        // When
        await driver.RunAsync(ProviderOperations.CreatePortalSession, StubAnswer.Ok());

        // Then
        Assert.Equal(ProviderOperations.CreatePortalSession, Assert.Single(driver.Since(mark)).Operation);
    }

    [Fact]
    public async Task GivenAnOperationTheContractDoesNotHave_WhenItIsCalled_ThenTheDriverRefusesIt()
    {
        // Given
        await using var services = new ServiceCollection().BuildServiceProvider();
        var driver = new ProviderDriver(Check(new FakeFixture(), services));

        // When
        var failure = await Record.ExceptionAsync(() =>
            driver.CallAsync((ProviderOperations)99, "kit-key", "when the stub answers Ok"));

        // Then
        Assert.IsType<UnreachableException>(failure);
    }

    private static ProviderAnswer Answer<T>(BillingResult<T> result) => ProviderAnswer.Of(result);

    private const string MappedCatalog = "kit-plan:price_month:price_year,kit-product:price_once";

    private const string EventBody = "{\"Id\":\"evt_1\",\"Type\":\"invoice.paid\",\"Created\":1768478400}";

    private static CheckContext Check(FakeFixture fixture, IServiceProvider services,
        string plans = "kit-plan:price_month:price_year", ProviderBreaks breaks = ProviderBreaks.Nothing,
        bool withSecret = true, ReferenceProofOptions? proofOptions = null)
    {
        // As the fixture does when the kit registers it: the stub goes by the options the provider is given
        fixture.FakeStub.ProofOptions = proofOptions ?? ReferenceProofOptions.Default;
        return new CheckContext(fixture,
            new FakeBillingProvider("fake", fixture.FakeStub, PlanMap.Parse(plans, "PLANS"),
                NullLogger<FakeBillingProvider>.Instance, breaks: breaks,
                webhookSecret: withSecret ? fixture.WebhookSecret : null, proofOptions: proofOptions),
            new FixedClock(ConformanceSuite<FakeFixture>.KitNow), new LogCapture(), "KIT_ABCDEF12",
            new Dictionary<string, string>(), services, proofOptions);
    }

    private static readonly ReferenceProofOptions AppOptions = new()
    {
        Label = "app/reference-proof/v0",
        ReferenceField = "app_ref",
        ProofField = "app_ref_proof"
    };

    private sealed class EmbeddedOnlyFixture : FakeFixture
    {
        public override ProviderCapabilities Capabilities =>
            base.Capabilities with { Styles = new HashSet<CheckoutStyles> { CheckoutStyles.Embedded } };
    }

    private sealed class BothStylesFixture : FakeFixture
    {
        public override ProviderCapabilities Capabilities => base.Capabilities with
        {
            Styles = new HashSet<CheckoutStyles> { CheckoutStyles.Embedded, CheckoutStyles.Hosted }
        };
    }
}
