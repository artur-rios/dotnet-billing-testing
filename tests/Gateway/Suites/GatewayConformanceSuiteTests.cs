using ArturRios.Billing.Testing.Tests.Gateway.Fakes;
using Xunit.Sdk;

namespace ArturRios.Billing.Testing.Tests.Gateway.Suites;

[Trait("Category", "Unit")]
public class GatewayConformanceSuiteTests
{
    [Fact]
    public async Task GivenAConformingFixture_WhenACheckRuns_ThenItPassesAgainstTheGatewayTheFixtureRegistered()
    {
        // Given
        var suite = new GatewayProbeConformanceOver<ProbeGatewayFixture>();

        // When
        await suite.CredentialsAreChecked();

        // Then
        var check = Assert.Single(suite.Contexts);
        Assert.Equal("probe", check.Gateway.Company);
        Assert.Same(check.Fixture.Stub, check.Stub);
        Assert.Equal(GatewayOperations.CheckCredentials, Assert.Single(check.Stub.Calls).Operation);
        Assert.StartsWith("KIT_", check.Prefix);
        Assert.Contains($"{check.Prefix}_API_KEY", check.Settings.Keys);
        Assert.Equal(GatewayConformanceSuite<ProbeGatewayFixture>.KitNow, check.Clock.Now);
        Assert.Equal("Checking credentials", Assert.Single(check.Logs.Lines).Message);
        Assert.Equal("probe", check.Capabilities.Company);
        Assert.Equal("Fake-Signature", check.Signer.SignatureHeaderName);
        Assert.Equal(TestContext.Current.CancellationToken, check.CancellationToken);
        Assert.NotNull(check.Services);
    }

    [Fact]
    public async Task GivenTwoChecks_WhenTheyRun_ThenEachHasItsOwnFixtureStubClockLogsAndPrefix()
    {
        // Given
        var suite = new GatewayProbeConformanceOver<ProbeGatewayFixture>();

        // When
        await suite.CredentialsAreChecked();
        await suite.CredentialsAreChecked();

        // Then
        var (first, second) = (suite.Contexts[0], suite.Contexts[1]);
        Assert.NotSame(first.Fixture, second.Fixture);
        Assert.NotSame(first.Clock, second.Clock);
        Assert.NotSame(first.Logs, second.Logs);
        Assert.NotEqual(first.Prefix, second.Prefix);
        Assert.Single(second.Stub.Calls);
    }

    public static TheoryData<string, Func<Task>> InvalidDeclarations => new()
    {
        { "declares no currency", () => new GatewayProbeConformanceOver<NoCurrencyGatewayFixture>().CredentialsAreChecked() },
        { "declares no method interface", () => new GatewayProbeConformanceOver<NoInterfaceGatewayFixture>().CredentialsAreChecked() },
        { "notification kind 'payment.succeeded' twice", () => new GatewayProbeConformanceOver<KindTwiceGatewayFixture>().CredentialsAreChecked() },
        { "not greater than zero", () => new GatewayProbeConformanceOver<ZeroToleranceGatewayFixture>().CredentialsAreChecked() },
        { "the declaration is missing", () => new GatewayProbeConformanceOver<NoDeclarationGatewayFixture>().CredentialsAreChecked() }
    };

    [Theory]
    [MemberData(nameof(InvalidDeclarations))]
    public async Task GivenAnInvalidGatewayDeclaration_WhenACheckRuns_ThenItFailsNamingTheFault(string fault,
        Func<Task> check)
    {
        // When
        var failure = await Record.ExceptionAsync(check);

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Contains(fault, failure.Message);
        Assert.Contains("Kit BR-24", failure.Message);
    }

    [Fact]
    public async Task GivenAGatewayWhoseRequestBypassesTheStub_WhenACheckRuns_ThenItFailsNamingTheStubsOnlyRule()
    {
        // When
        var failure = await Record.ExceptionAsync(
            new GatewayProbeConformanceOver<BypassingGatewayFixture>().CredentialsAreChecked);

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Contains("Kit BR-20", failure.Message);
        Assert.Contains("https://api.company.invalid/v1/account", failure.Message);
    }

    [Fact]
    public async Task GivenABypassInACheckThatOtherwisePasses_WhenTheCheckRuns_ThenItStillFailsOnTheStubsOnlyRule()
    {
        // When
        var failure = await Record.ExceptionAsync(
            new GatewayProbeConformanceOver<BypassingGatewayFixture>().CredentialsAreAsked);

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Contains("Kit BR-20", failure.Message);
        Assert.DoesNotContain("also failed", failure.Message);
    }

    [Fact]
    public async Task GivenAFixtureThatRegistersNoGateway_WhenACheckRuns_ThenItFailsNamingTheRegistration()
    {
        // When
        var failure = await Record.ExceptionAsync(
            new GatewayProbeConformanceOver<RegistersNoGatewayFixture>().CredentialsAreChecked);

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Contains("FR-GP-02", failure.Message);
        Assert.Contains("IPaymentGateway", failure.Message);
    }

    [Fact]
    public async Task GivenAFixtureWhoseRegistrationThrows_WhenACheckRuns_ThenItFailsNamingTheRegistrationAndTheError()
    {
        // When
        var failure = await Record.ExceptionAsync(
            new GatewayProbeConformanceOver<MissingKeyGatewayFixture>().CredentialsAreChecked);

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Contains("FR-GP-02", failure.Message);
        Assert.Contains("_API_KEY is required", failure.Message);
    }

    [Fact]
    public async Task GivenNoCheckBody_WhenACheckRuns_ThenItThrows()
    {
        // When / Then
        await Assert.ThrowsAsync<ArgumentNullException>(() => new NullBodyGatewayProbe().Run());
    }

    private sealed class NullBodyGatewayProbe : GatewayConformanceSuite<ProbeGatewayFixture>
    {
        public Task Run() => CheckAsync(null!);
    }
}
