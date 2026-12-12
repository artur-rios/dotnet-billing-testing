using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;
using Xunit.Sdk;

namespace ArturRios.Billing.Testing;

/// <summary>
/// The base of every generic conformance suite. Each check runs through <see cref="CheckAsync"/>, which validates the
/// fixture's capability declaration, builds the provider under test afresh through the fixture, and fails the check
/// when the provider sends a request around the stub.
/// </summary>
/// <typeparam name="TFixture">The provider's fixture, created afresh for every check.</typeparam>
/// <remarks>
/// A provider's test project derives each suite once per fixture, and xUnit runs the inherited checks. Every check
/// carries the <c>Category</c> trait <c>Unit</c>: it runs against an in-memory stub. A failure names the rule it
/// enforces: <c>Core BR-xx</c> for an <c>ArturRios.Billing</c> business rule, <c>Kit …</c> for one of the kit's own.
/// </remarks>
[Trait("Category", "Unit")]
public abstract class ConformanceSuite<TFixture> where TFixture : IBillingProviderFixture, new()
{
    /// <summary>The time every check's clock starts at: 2026-01-15 12:00:00 UTC.</summary>
    public static DateTimeOffset KitNow { get; } = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// Runs one check against a provider under test built for it alone: a fresh fixture, fixed clock and log capture,
    /// and the fixture's settings under a fresh kit prefix.
    /// </summary>
    /// <param name="check">The check's body, which asserts the rule it names.</param>
    /// <returns>A task that completes when the check passes, and fails with the check's failure otherwise.</returns>
    /// <remarks>
    /// The check fails, before the provider is built, when the capability declaration is invalid; when the fixture
    /// registers no provider or its registration throws; and, whatever the body concluded, when the provider sent a
    /// request through an <see cref="IHttpClientFactory"/> client that does not reach the stub.
    /// </remarks>
    protected async Task CheckAsync(Func<CheckContext, Task> check)
    {
        ArgumentNullException.ThrowIfNull(check);
        var fixture = new TFixture();
        var faults = fixture.Capabilities?.Validate() ?? ["is missing"];
        if (faults.Count > 0)
        {
            Fail(KitRules.CapabilityDeclaration, "a valid capability declaration",
                $"the declaration {string.Join("; it ", faults)}");
        }

        var clock = new FixedClock(KitNow);
        var logs = new LogCapture();
        var prefix = $"KIT_{Guid.NewGuid():N}"[..12].ToUpperInvariant();
        var settings = new Dictionary<string, string>(
            fixture.Settings(prefix, ConformanceCatalog.Default) ?? new Dictionary<string, string>(),
            StringComparer.Ordinal);
        var bypasses = new ConcurrentQueue<string>();

        await using var services = Build(fixture, prefix, settings, clock, logs, bypasses);
        var context = new CheckContext(fixture, Resolve(services), clock, logs, prefix, settings, services);

        ExceptionDispatchInfo? failure = null;
        try
        {
            await check(context);
        }
        catch (Exception exception)
        {
            failure = ExceptionDispatchInfo.Capture(exception);
        }

        if (!bypasses.IsEmpty)
        {
            Fail(KitRules.StubsOnly, "every request of the provider to reach the fixture's stub",
                $"it sent {string.Join(", ", bypasses)} around it" +
                (failure is null ? "" : $"; the check also failed: {failure.SourceException.Message}"));
        }

        failure?.Throw();
    }

    /// <summary>Fails the check, naming the rule it enforces, what it expected and what happened.</summary>
    /// <param name="rule">The rule, such as <c>Core BR-01</c>.</param>
    /// <param name="expected">What the rule expects.</param>
    /// <param name="actual">What the provider did.</param>
    protected static void Fail(string rule, string expected, string actual) =>
        throw Failure(rule, expected, actual);

    /// <summary>
    /// Fails the check, naming the catalog code, when the provider refused a call because its settings do not map the
    /// code: a Rejected result with <see cref="BillingErrorCodes.UnknownPlan"/>,
    /// <see cref="BillingErrorCodes.UnknownProduct"/> or <see cref="BillingErrorCodes.UnknownCoupon"/>.
    /// </summary>
    /// <param name="result">The provider's answer to a call that used the code.</param>
    /// <param name="catalogCode">The catalog code the call used.</param>
    /// <typeparam name="T">The call's value type.</typeparam>
    protected static void RequireCatalogMapped<T>(BillingResult<T> result, string catalogCode)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.Outcome == BillingOutcomes.Rejected && result.ErrorCode is BillingErrorCodes.UnknownPlan
                or BillingErrorCodes.UnknownProduct or BillingErrorCodes.UnknownCoupon)
        {
            Fail(KitRules.Catalog, $"the fixture's settings to map the catalog code '{catalogCode}'",
                $"the provider refused it with {result.ErrorCode}");
        }
    }

    private static ServiceProvider Build(TFixture fixture, string prefix, Dictionary<string, string> settings,
        FixedClock clock, LogCapture logs, ConcurrentQueue<string> bypasses)
    {
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(logs));
        services.AddSingleton<TimeProvider>(clock);
        services.ConfigureHttpClientDefaults(client =>
            client.ConfigurePrimaryHttpMessageHandler(() => new StubsOnlyGuard(bypasses)));
        try
        {
            fixture.Register(services, name => settings.GetValueOrDefault(name), prefix,
                ReferenceProofOptions.Default);
        }
        catch (Exception exception)
        {
            throw Failure(KitRules.Registration, "the fixture to register its provider from the settings it gave",
                $"registering threw {exception.GetType().Name}: {exception.Message}");
        }

        return services.BuildServiceProvider();
    }

    private static FailException Failure(string rule, string expected, string actual) =>
        FailException.ForFailure($"{rule}: expected {expected}, but {actual}.");

    private static IBillingProvider Resolve(ServiceProvider services)
    {
        var provider = services.GetService<IBillingProvider>();
        if (provider is null)
        {
            Fail(KitRules.Registration, $"the fixture to register an {nameof(IBillingProvider)}",
                "it registered none");
        }

        return provider!;
    }
}
