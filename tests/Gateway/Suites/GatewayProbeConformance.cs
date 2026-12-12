using ArturRios.Billing.Gateway;
using ArturRios.Billing.Testing.Tests.Gateway.Fakes;

namespace ArturRios.Billing.Testing.Tests.Gateway.Suites;

/// <summary>Probe checks over <see cref="GatewayConformanceSuite{TFixture}"/>, standing in for the gateway suites.</summary>
public abstract class GatewayProbeConformance<TFixture> : GatewayConformanceSuite<TFixture>
    where TFixture : IPaymentGatewayFixture, new()
{
    public List<GatewayCheckContext> Contexts { get; } = [];

    [Fact]
    public Task CredentialsAreChecked() => CheckAsync(async check =>
    {
        Contexts.Add(check);
        var result = await check.Gateway.CheckCredentialsAsync(check.CancellationToken);
        if (result.Outcome != GatewayOutcomes.Succeeded)
        {
            Fail("Probe rule", "the credentials Succeeded", $"they were {result.Outcome}");
        }
    });

    [Fact]
    public Task CredentialsAreAsked() => CheckAsync(async check =>
    {
        Contexts.Add(check);
        await check.Gateway.CheckCredentialsAsync(check.CancellationToken);
    });
}

/// <summary>The probe suite over any fixture; internal, so xUnit does not discover it.</summary>
internal sealed class GatewayProbeConformanceOver<TFixture> : GatewayProbeConformance<TFixture>
    where TFixture : IPaymentGatewayFixture, new();

/// <summary>A gateway test project's derivation: xUnit runs its inherited checks.</summary>
public sealed class GatewayProbeOverProbeFixture : GatewayProbeConformance<ProbeGatewayFixture>;
