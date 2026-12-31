using ArturRios.Billing.Testing.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace ArturRios.Billing.Testing.Tests.Suites;

/// <summary>
/// A suite of probe checks over <see cref="ConformanceSuite{TFixture}"/>, standing in for the kit's real suites.
/// </summary>
public abstract class ProbeConformance<TFixture> : ConformanceSuite<TFixture> where TFixture : IBillingProviderFixture, new()
{
    public List<CheckContext> Contexts { get; } = [];

    public List<TimeProvider> TimeProviders { get; } = [];

    public static void RequireMapped<T>(BillingResult<T> result, string catalogCode) =>
        RequireCatalogMapped(result, catalogCode);

    [Fact]
    public Task PricesAreRead() => CheckAsync(async check =>
    {
        Contexts.Add(check);
        TimeProviders.Add(check.Services.GetRequiredService<TimeProvider>());
        var prices = await check.Provider.GetPricesAsync(check.CancellationToken);
        if (prices.Outcome != BillingOutcomes.Ok)
        {
            Fail("Probe rule", "prices read Ok", $"they were {prices.Outcome}");
        }
    });

    [Fact]
    public Task PlanIsChanged() => CheckAsync(async check =>
    {
        Contexts.Add(check);
        var change = await check.Provider.ChangePlanAsync("sub_probe", check.Catalog.PlanCode, BillingCycles.Monthly,
            "key-probe", check.CancellationToken);
        RequireCatalogMapped(change, check.Catalog.PlanCode);
        if (change.Outcome != BillingOutcomes.Ok)
        {
            Fail("Probe rule", "the plan change Ok", $"it was {change.Outcome}");
        }
    });
}

/// <summary>
/// The probe suite over any fixture, which the tests close and call checks on directly. Internal, so xUnit does not
/// discover it: only the tests run its checks, each over the fixture it is closed with.
/// </summary>
internal sealed class ProbeConformanceOver<TFixture> : ProbeConformance<TFixture>
    where TFixture : IBillingProviderFixture, new();

/// <summary>Runs a check with no body.</summary>
internal sealed class NullBodyProbe : ConformanceSuite<FakeFixture>
{
    public Task Run() => CheckAsync(null!);
}

/// <summary>Runs a check whose provider is registered with reference proof options of the test's own.</summary>
internal sealed class ProofOptionsProbe : ConformanceSuite<FakeFixture>
{
    public CheckContext? Context { get; private set; }

    public Task Run(ReferenceProofOptions proofOptions) => CheckAsync(check =>
    {
        Context = check;
        return Task.CompletedTask;
    }, proofOptions);
}

/// <summary>Runs a check that registers the provider under test again itself, as the settings suite's checks do.</summary>
internal sealed class RegistrationProbe<TFixture> : ConformanceSuite<TFixture>
    where TFixture : IBillingProviderFixture, new()
{
    public CheckContext? Context { get; private set; }

    public Task Run(Func<CheckContext, ProviderRegistrar, Task> body) => CheckRegistrationsAsync((check, registrar) =>
    {
        Context = check;
        return body(check, registrar);
    });
}

/// <summary>A provider test project's derivation over the conforming fixture: xUnit runs its inherited checks.</summary>
public sealed class ProbeOverFakeFixture : ProbeConformance<FakeFixture>;

/// <summary>A second derivation, over the second configuration: it runs and reports apart (AF-02).</summary>
public sealed class ProbeOverSecondConfiguration : ProbeConformance<SecondConfigurationFixture>;
