using ArturRios.Billing.Testing.Tests.Fakes;
using Xunit.Sdk;

namespace ArturRios.Billing.Testing.Tests.Suites;

[Trait("Category", "Unit")]
public class ConformanceSuiteTests
{
    [Fact]
    public async Task GivenAConformingFixture_WhenACheckRuns_ThenItPassesAgainstTheProviderTheFixtureRegistered()
    {
        // Given
        var suite = new ProbeConformanceOver<FakeFixture>();

        // When
        await suite.PricesAreRead();

        // Then
        var check = Assert.Single(suite.Contexts);
        Assert.Equal("fake", check.Provider.Name);
        Assert.IsType<FakeFixture>(check.Fixture);
        Assert.Same(check.Fixture.Stub, check.Stub);
        Assert.Equal(ProviderOperations.GetPrices, Assert.Single(check.Stub.Calls).Operation);
    }

    [Fact]
    public async Task GivenACheck_WhenItRuns_ThenTheProviderReadsTheFixturesSettingsUnderAKitPrefix()
    {
        // Given
        var suite = new ProbeConformanceOver<FakeFixture>();

        // When
        await suite.PricesAreRead();

        // Then
        var check = Assert.Single(suite.Contexts);
        Assert.StartsWith("KIT_", check.Prefix);
        Assert.All(check.Settings.Keys, name => Assert.StartsWith($"{check.Prefix}_", name));
        Assert.Contains($"{check.Prefix}_API_KEY", check.Settings.Keys);
    }

    [Fact]
    public async Task GivenTwoChecks_WhenTheyRun_ThenEachHasItsOwnFixtureStubClockLogsAndPrefix()
    {
        // Given
        var suite = new ProbeConformanceOver<FakeFixture>();

        // When
        await suite.PricesAreRead();
        await suite.PricesAreRead();

        // Then
        Assert.Equal(2, suite.Contexts.Count);
        var (first, second) = (suite.Contexts[0], suite.Contexts[1]);
        Assert.NotSame(first.Fixture, second.Fixture);
        Assert.NotSame(first.Stub, second.Stub);
        Assert.NotSame(first.Clock, second.Clock);
        Assert.NotSame(first.Logs, second.Logs);
        Assert.NotEqual(first.Prefix, second.Prefix);
        Assert.Single(second.Stub.Calls);
    }

    [Fact]
    public async Task GivenACheck_WhenItRuns_ThenItsClockStartsAtTheKitsFixedTimeAndIsTheProvidersTimeProvider()
    {
        // Given
        var suite = new ProbeConformanceOver<FakeFixture>();

        // When
        await suite.PricesAreRead();

        // Then
        var check = Assert.Single(suite.Contexts);
        Assert.Equal(ConformanceSuite<FakeFixture>.KitNow, check.Clock.Now);
        Assert.Same(check.Clock, Assert.Single(suite.TimeProviders));
    }

    [Fact]
    public async Task GivenACheck_WhenTheProviderLogs_ThenTheLinesAreInTheChecksLogCapture()
    {
        // Given
        var suite = new ProbeConformanceOver<FakeFixture>();

        // When
        await suite.PricesAreRead();

        // Then
        var line = Assert.Single(Assert.Single(suite.Contexts).Logs.Lines);
        Assert.Equal("Serving GetPrices", line.Message);
    }

    [Fact]
    public async Task GivenACheck_WhenItRuns_ThenItIsHandedTheCatalogTheCapabilitiesAndTheSigner()
    {
        // Given
        var suite = new ProbeConformanceOver<FakeFixture>();

        // When
        await suite.PricesAreRead();

        // Then
        var check = Assert.Single(suite.Contexts);
        Assert.Same(ConformanceCatalog.Default, check.Catalog);
        Assert.Equal(TimeSpan.FromMinutes(5), check.Capabilities.WebhookTolerance);
        Assert.Equal("Fake-Signature", check.Signer.SignatureHeaderName);
        Assert.Equal(TestContext.Current.CancellationToken, check.CancellationToken);
    }

    public static TheoryData<string, Func<Task>> InvalidDeclarations => new()
    {
        { "declares no checkout style", () => new ProbeConformanceOver<NoStyleFixture>().PricesAreRead() },
        { "declares no checkout style", () => new ProbeConformanceOver<NoStyleFixture>().PlanIsChanged() },
        { "subscription status 'active' twice", () => new ProbeConformanceOver<StatusTwiceFixture>().PricesAreRead() },
        { "subscription status 'active' twice", () => new ProbeConformanceOver<StatusTwiceFixture>().PlanIsChanged() },
        { "not greater than zero", () => new ProbeConformanceOver<ZeroToleranceFixture>().PricesAreRead() },
        { "not greater than zero", () => new ProbeConformanceOver<ZeroToleranceFixture>().PlanIsChanged() }
    };

    [Theory]
    [MemberData(nameof(InvalidDeclarations))]
    public async Task GivenAnInvalidCapabilityDeclaration_WhenAnyCheckOfTheSuiteRuns_ThenItFailsNamingTheFault(
        string fault, Func<Task> check)
    {
        // When
        var failure = await Record.ExceptionAsync(check);

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Contains(fault, failure.Message);
        Assert.Contains("Kit BR-06", failure.Message);
    }

    [Fact]
    public async Task GivenACheck_WhenItRuns_ThenTheFixtureIsRegisteredWithTheLibrarysDefaultProofOptions()
    {
        // Given
        var suite = new ProbeConformanceOver<FakeFixture>();

        // When
        await suite.PricesAreRead();

        // Then: the check knows them, and the fixture told its stub
        var check = Assert.Single(suite.Contexts);
        Assert.Same(ReferenceProofOptions.Default, check.ProofOptions);
        Assert.Same(ReferenceProofOptions.Default, Assert.IsType<FakeFixture>(check.Fixture).FakeStub.ProofOptions);
    }

    [Fact]
    public async Task GivenProofOptionsOfASuitesOwn_WhenACheckRunsWithThem_ThenTheFixtureIsRegisteredWithThem()
    {
        // Given
        var options = new ReferenceProofOptions { Label = "app/v0", ReferenceField = "app_ref", ProofField = "app_proof" };
        var suite = new ProofOptionsProbe();

        // When
        await suite.Run(options);

        // Then: the check knows them, and the fixture told its stub
        Assert.NotNull(suite.Context);
        Assert.Same(options, suite.Context.ProofOptions);
        Assert.Same(options, Assert.IsType<FakeFixture>(suite.Context.Fixture).FakeStub.ProofOptions);
    }

    [Fact]
    public async Task GivenAnInvalidCapabilityDeclaration_WhenACheckRuns_ThenTheProviderIsNeverCalled()
    {
        // Given
        var suite = new ProbeConformanceOver<NoStyleFixture>();

        // When
        await Record.ExceptionAsync(suite.PricesAreRead);

        // Then
        Assert.Empty(suite.Contexts);
    }

    [Fact]
    public async Task GivenTwoConfigurations_WhenEachDerivationRuns_ThenEachRunsItsOwnProviderIndependently()
    {
        // Given
        var first = new ProbeConformanceOver<FakeFixture>();
        var second = new ProbeConformanceOver<SecondConfigurationFixture>();

        // When
        await first.PricesAreRead();
        await second.PricesAreRead();

        // Then
        Assert.Equal("fake", Assert.Single(first.Contexts).Provider.Name);
        Assert.Equal("fake-second", Assert.Single(second.Contexts).Provider.Name);
        Assert.Single(first.Contexts[0].Stub.Calls);
        Assert.Single(second.Contexts[0].Stub.Calls);
    }

    [Fact]
    public async Task GivenSettingsThatDoNotMapTheCatalogPlan_WhenACheckNeedingItRuns_ThenItFailsNamingTheCatalogCode()
    {
        // Given
        var suite = new ProbeConformanceOver<UnmappedPlanFixture>();

        // When
        var failure = await Record.ExceptionAsync(suite.PlanIsChanged);

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Contains("'kit-plan'", failure.Message);
        Assert.Contains("FR-PL-08", failure.Message);
    }

    [Fact]
    public async Task GivenSettingsThatDoNotMapTheCatalogPlan_WhenACheckNotNeedingItRuns_ThenItPasses()
    {
        // Given
        var suite = new ProbeConformanceOver<UnmappedPlanFixture>();

        // When
        var failure = await Record.ExceptionAsync(suite.PricesAreRead);

        // Then
        Assert.Null(failure);
    }

    [Theory]
    [InlineData(BillingErrorCodes.UnknownProduct, "kit-product")]
    [InlineData(BillingErrorCodes.UnknownCoupon, "kit-coupon")]
    [InlineData(BillingErrorCodes.UnknownPlan, "kit-plan")]
    public void GivenARefusalForAnUnmappedCode_WhenTheCatalogIsRequired_ThenItFailsNamingTheCatalogCode(string code,
        string catalogCode)
    {
        // When
        var failure = Record.Exception(() =>
            ProbeConformanceOver<FakeFixture>.RequireMapped(BillingResult<bool>.Rejected(code), catalogCode));

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Contains($"'{catalogCode}'", failure.Message);
        Assert.Contains(code, failure.Message);
    }

    public static TheoryData<BillingResult<bool>> ResultsThatSayNothingOfTheCatalog => new()
    {
        BillingResult<bool>.Ok(true),
        BillingResult<bool>.Unavailable(),
        BillingResult<bool>.Rejected(BillingErrorCodes.QuantityInvalid),
        BillingResult<bool>.Rejected("provider_said_no")
    };

    [Theory]
    [MemberData(nameof(ResultsThatSayNothingOfTheCatalog))]
    public void GivenAResultThatIsNoUnmappedCodeRefusal_WhenTheCatalogIsRequired_ThenItDoesNotFail(
        BillingResult<bool> result)
    {
        // When
        var failure = Record.Exception(() => ProbeConformanceOver<FakeFixture>.RequireMapped(result, "kit-plan"));

        // Then
        Assert.Null(failure);
    }

    [Fact]
    public void GivenNoResult_WhenTheCatalogIsRequired_ThenItThrows()
    {
        // When / Then
        Assert.Throws<ArgumentNullException>(() =>
            ProbeConformanceOver<FakeFixture>.RequireMapped<bool>(null!, "kit-plan"));
    }

    [Fact]
    public async Task GivenAFixtureWithNoDeclaration_WhenACheckRuns_ThenItFailsSayingTheDeclarationIsMissing()
    {
        // When
        var failure = await Record.ExceptionAsync(new ProbeConformanceOver<NoDeclarationFixture>().PricesAreRead);

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Contains("Kit BR-06", failure.Message);
        Assert.Contains("the declaration is missing", failure.Message);
    }

    [Fact]
    public async Task GivenAFixtureThatGivesNoSettings_WhenACheckRuns_ThenItsRegistrationFindsNoneAndTheCheckFails()
    {
        // When
        var failure = await Record.ExceptionAsync(new ProbeConformanceOver<NoSettingsFixture>().PricesAreRead);

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Contains("FR-PL-02", failure.Message);
    }

    [Fact]
    public async Task GivenNoCheckBody_WhenACheckRuns_ThenItThrows()
    {
        // When / Then
        await Assert.ThrowsAsync<ArgumentNullException>(() => new NullBodyProbe().Run());
    }

    [Fact]
    public async Task GivenAProviderWhoseRequestBypassesTheStub_WhenACheckRuns_ThenItFailsNamingTheStubsOnlyRule()
    {
        // Given
        var suite = new ProbeConformanceOver<BypassesTheStubFixture>();

        // When
        var failure = await Record.ExceptionAsync(suite.PricesAreRead);

        // Then: the check's own failure (prices Unavailable) gives way to the cause
        Assert.IsType<FailException>(failure);
        Assert.Contains("Kit BR-20", failure.Message);
        Assert.Contains("https://api.fake.invalid/v1/prices", failure.Message);
        Assert.Contains("Probe rule", failure.Message);
    }

    [Fact]
    public async Task GivenAProviderWhoseHttpClientIsRoutedThroughTheStub_WhenACheckRuns_ThenItPasses()
    {
        // Given
        var suite = new ProbeConformanceOver<HttpStubFixture>();

        // When
        await suite.PricesAreRead();

        // Then
        var fixture = Assert.IsType<HttpStubFixture>(Assert.Single(suite.Contexts).Fixture);
        Assert.True(Assert.Single(fixture.Handler.Requests).Matched);
    }

    [Fact]
    public async Task GivenAFixtureThatRegistersNoProvider_WhenACheckRuns_ThenItFailsNamingTheRegistration()
    {
        // Given
        var suite = new ProbeConformanceOver<RegistersNothingFixture>();

        // When
        var failure = await Record.ExceptionAsync(suite.PricesAreRead);

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Contains("FR-PL-02", failure.Message);
        Assert.Contains(nameof(IBillingProvider), failure.Message);
    }

    [Fact]
    public async Task GivenAFixtureWhoseRegistrationThrows_WhenACheckRuns_ThenItFailsNamingTheRegistrationAndTheError()
    {
        // Given
        var suite = new ProbeConformanceOver<MissingKeyFixture>();

        // When
        var failure = await Record.ExceptionAsync(suite.PricesAreRead);

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Contains("FR-PL-02", failure.Message);
        Assert.Contains("_API_KEY is required", failure.Message);
    }

    [Fact]
    public async Task GivenACheck_WhenItsProviderIsRegistered_ThenTheNamesOfTheSettingsItReadAreKept()
    {
        // Given
        var suite = new ProbeConformanceOver<FakeFixture>();

        // When
        await suite.PricesAreRead();

        // Then: the fake package's four, in the order it asks for them
        var check = Assert.Single(suite.Contexts);
        Assert.Equal(
        [
            $"{check.Prefix}_API_KEY", $"{check.Prefix}_WEBHOOK_SECRET", $"{check.Prefix}_PLANS",
            $"{check.Prefix}_COUPONS"
        ], check.SettingsRead);
    }

    [Fact]
    public async Task GivenACheck_WhenItRegistersTheProviderAgain_ThenAFreshFixtureIsRegisteredFromItsOwnSettingsUnderTheChecksPrefix()
    {
        // Given
        var probe = new RegistrationProbe<FakeFixture>();
        var offered = new List<IReadOnlyDictionary<string, string>>();
        var attempts = new List<RegistrationAttempt>();

        // When: the check registers twice more, from everything each fixture gives
        await probe.Run(async (_, registrar) =>
        {
            foreach (var circumstance in new[] { "a second registration", "a third registration" })
            {
                attempts.Add(await registrar.RegisterAsync(circumstance, settings =>
                {
                    offered.Add(settings);
                    return settings;
                }));
            }
        });

        // Then: each succeeds, from settings of its own fixture (the fake makes an API key for each), under the same
        // prefix, and the check's own fixture and its stub are left as they were
        var check = probe.Context!;
        Assert.All(attempts, attempt => Assert.Null(attempt.Failure));
        Assert.Equal(["a second registration", "a third registration"], attempts.Select(attempt => attempt.Circumstance));
        Assert.All(attempts, attempt => Assert.Equal(check.Settings.Keys.Order(), attempt.Settings.Keys.Order()));
        Assert.All(attempts, attempt => Assert.Equal(attempt.Settings, attempt.Offered));
        Assert.Equal(attempts.Select(attempt => attempt.Settings), offered);
        var keys = attempts.Select(attempt => attempt.Settings[$"{check.Prefix}_API_KEY"])
            .Append(check.Settings[$"{check.Prefix}_API_KEY"]).ToList();
        Assert.Equal(3, keys.Distinct().Count());
        Assert.Empty(check.Stub.Calls);
        Assert.Equal(4, check.SettingsRead.Count);
    }

    [Fact]
    public async Task GivenACheck_WhenARegistrationItMakesFails_ThenTheFailureIsGivenBackAndTheCheckGoesOn()
    {
        // Given
        var probe = new RegistrationProbe<FakeFixture>();
        RegistrationAttempt? attempt = null;

        // When: the provider is offered nothing
        await probe.Run(async (_, registrar) =>
            attempt = await registrar.RegisterAsync("registration from nothing", _ => new Dictionary<string, string>()));

        // Then
        Assert.NotNull(attempt);
        Assert.Empty(attempt.Offered);
        Assert.Equal(4, attempt.Settings.Count);
        Assert.Equal($"The setting {probe.Context!.Prefix}_API_KEY is required and is not set.",
            Assert.IsType<InvalidOperationException>(attempt.Failure).Message);
    }

    [Fact]
    public async Task GivenAProviderThatChecksItsSettingsWhenBuilt_WhenARegistrationACheckMakesFails_ThenTheFailureIsGivenBackAndItsLinesAreTheChecks()
    {
        // Given: a package that reads its settings when its provider is resolved, and logs why it refuses to start
        var probe = new RegistrationProbe<ChecksItsSettingsWhenBuiltFixture>();
        RegistrationAttempt? attempt = null;

        // When
        await probe.Run(async (check, registrar) => attempt = await registrar.RegisterAsync(
            "registration without its API key",
            settings => settings.Where(setting => setting.Key != $"{check.Prefix}_API_KEY").ToDictionary()));

        // Then: the line is in the check's own log capture, where the check's audit reads it
        var check = probe.Context!;
        Assert.IsType<InvalidOperationException>(attempt?.Failure);
        Assert.Equal($"Cannot start: The setting {check.Prefix}_API_KEY is required and is not set.",
            Assert.Single(check.Logs.Lines).Message);
    }

    [Fact]
    public async Task GivenAProviderThatLogsItsApiKeyWhenBuilt_WhenACheckRegistersItAgain_ThenTheCheckFailsOnTheLoggingRuleNamingThatRegistration()
    {
        // Given: the second fixture's API key is another than the check's own, and is looked for all the same
        var probe = new RegistrationProbe<FakeFixture>();
        var leaking = new RegistrationProbe<LogsItsApiKeyWhenItRefusesToStartFixture>();

        // When
        var conforming = await Record.ExceptionAsync(() => probe.Run((_, registrar) =>
            registrar.RegisterAsync("registration without a webhook secret", WithoutTheWebhookSecret)));
        var failure = await Record.ExceptionAsync(() => leaking.Run((_, registrar) =>
            registrar.RegisterAsync("registration without a webhook secret", WithoutTheWebhookSecret)));

        // Then
        Assert.Null(conforming);
        Assert.IsType<FailException>(failure);
        Assert.Matches("^Kit BR-16 \\(the contract's logging prohibition\\): expected no log line to carry a customer, " +
                       "subscription or checkout id, a reference, a key, a secret or a body the kit used, but a line " +
                       "logged at Error by 'ArturRios.Billing.Testing.Tests.Fakes.FakeBillingProvider' during " +
                       "registration without a webhook secret carries the value of the setting " +
                       "KIT_[0-9A-F]{8}_API_KEY in its message\\.$", failure.Message);

        static IReadOnlyDictionary<string, string> WithoutTheWebhookSecret(IReadOnlyDictionary<string, string> settings) =>
            settings.Where(setting => !setting.Key.EndsWith("_WEBHOOK_SECRET", StringComparison.Ordinal)).ToDictionary();
    }

    [Fact]
    public void GivenTheSuiteBase_WhenItsCategoryIsRead_ThenEveryDerivedCheckIsAUnitTest()
    {
        // When
        var traits = typeof(ConformanceSuite<>).GetCustomAttributes(typeof(TraitAttribute), inherit: true)
            .Cast<TraitAttribute>();

        // Then
        Assert.Contains(traits, trait => trait is { Name: "Category", Value: "Unit" });
    }

    [Fact]
    public void GivenTheKitAssembly_WhenItsReferencesAreRead_ThenItReferencesTheCoreAndTheGatewayContractOnly()
    {
        // When
        var family = typeof(ConformanceSuite<>).Assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name)
            .Where(name => name!.StartsWith("ArturRios.", StringComparison.Ordinal));

        // Then: never a provider or gateway package (Kit BR-01, BR-23)
        Assert.All(family, name => Assert.Contains(name, new[] { "ArturRios.Billing", "ArturRios.Billing.Gateway" }));
    }
}
