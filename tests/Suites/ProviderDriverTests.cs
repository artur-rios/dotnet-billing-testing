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

    private static CheckContext Check(FakeFixture fixture, IServiceProvider services,
        string plans = "kit-plan:price_month:price_year") => new(fixture,
        new FakeBillingProvider("fake", fixture.FakeStub, PlanMap.Parse(plans, "PLANS"),
            NullLogger<FakeBillingProvider>.Instance), new FixedClock(ConformanceSuite<FakeFixture>.KitNow),
        new LogCapture(), "KIT_ABCDEF12", new Dictionary<string, string>(), services);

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
