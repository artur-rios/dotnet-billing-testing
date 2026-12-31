using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit.Sdk;

namespace ArturRios.Billing.Testing;

/// <summary>
/// What every check of every suite shares: the fixed start time, a fresh kit prefix, services with the log capture,
/// the clock and the stubs-only guard installed, and the rule that a request around the stub fails the check.
/// </summary>
internal sealed class CheckLifecycle
{
    public static readonly DateTimeOffset KitNow = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly ConcurrentQueue<string> _bypasses = new();

    public FixedClock Clock { get; } = new(KitNow);

    public LogCapture Logs { get; } = new();

    public string Prefix { get; } = $"KIT_{Guid.NewGuid():N}"[..12].ToUpperInvariant();

    public static FailException Failure(string rule, string expected, string actual) =>
        FailException.ForFailure($"{rule}: expected {expected}, but {actual}.");

    public static void Validate(IReadOnlyList<string>? faults, string rule)
    {
        faults ??= ["is missing"];
        if (faults.Count > 0)
        {
            throw Failure(rule, "a valid capability declaration", $"the declaration {string.Join("; it ", faults)}");
        }
    }

    public static void RequireCatalogMapped<T>(BillingResult<T> result, string catalogCode)
    {
        if (result.Outcome == BillingOutcomes.Rejected && result.ErrorCode is BillingErrorCodes.UnknownPlan
                or BillingErrorCodes.UnknownProduct or BillingErrorCodes.UnknownCoupon)
        {
            throw Failure(KitRules.Catalog, $"the fixture's settings to map the catalog code '{catalogCode}'",
                $"the provider refused it with {result.ErrorCode}");
        }
    }

    public static Dictionary<string, string> Copy(IReadOnlyDictionary<string, string>? settings) =>
        new(settings ?? new Dictionary<string, string>(), StringComparer.Ordinal);

    // What is registered is the fixture's provider or gateway, from the settings the fixture gave, unless the suite
    // says what else it expects to register: billing off, which has no fixture and no setting.
    public ServiceProvider Build(Action<IServiceCollection> register, string registrationRule,
        string expected = "the fixture to register from the settings it gave")
    {
        var services = Services();
        try
        {
            register(services);
        }
        catch (Exception exception)
        {
            throw Failure(registrationRule, expected,
                $"registering threw {exception.GetType().Name}: {exception.Message}");
        }

        return services.BuildServiceProvider();
    }

    // Registers once more inside a check, into services like the check's own: the same log capture, clock and
    // stubs-only guard. What registering, building the services or resolving the service threw is given back, not
    // thrown: a registration meant to fail is no failure of the check. The services are disposed before it returns.
    public async Task<Exception?> TryRegisterAsync<T>(Action<IServiceCollection> register) where T : class
    {
        try
        {
            var services = Services();
            register(services);
            await using var built = services.BuildServiceProvider();
            built.GetService<T>();
        }
        catch (Exception exception)
        {
            return exception;
        }

        return null;
    }

    // The services every check registers into before its fixture: logging into Logs, the clock, and the
    // stubs-only guard under every IHttpClientFactory client.
    public ServiceCollection Services()
    {
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(Logs));
        services.AddSingleton<TimeProvider>(Clock);
        services.ConfigureHttpClientDefaults(client =>
            client.ConfigurePrimaryHttpMessageHandler(() => new StubsOnlyGuard(_bypasses)));
        return services;
    }

    public static T Resolve<T>(ServiceProvider services, string registrationRule, string registrant = "the fixture")
        where T : class => services.GetService<T>() ?? throw Failure(registrationRule,
        $"{registrant} to register an {typeof(T).Name}", "it registered none");

    // Runs a check's body. A request sent around the stub fails the check whatever the body concluded; the audit, when
    // there is one, is held only once the body has passed, so a check's own failure is never hidden by it. A suite
    // with no stub for a request to reach says so in what it expects of every request.
    public async Task RunAsync(Func<Task> check, Action? audit = null,
        string everyRequest = "every request to reach the fixture's stub")
    {
        ExceptionDispatchInfo? failure = null;
        try
        {
            await check();
        }
        catch (Exception exception)
        {
            failure = ExceptionDispatchInfo.Capture(exception);
        }

        if (!_bypasses.IsEmpty)
        {
            throw Failure(KitRules.StubsOnly, everyRequest,
                $"one was sent around it: {string.Join(", ", _bypasses)}" +
                (failure is null ? "" : $"; the check also failed: {failure.SourceException.Message}"));
        }

        failure?.Throw();
        audit?.Invoke();
    }
}
