using ArturRios.Billing.Gateway;
using Xunit;

namespace ArturRios.Billing.Testing;

/// <summary>
/// The base of both gateway suites. Each check runs through <see cref="CheckAsync"/>, which validates the fixture's
/// gateway capability declaration, builds the gateway under test afresh through the fixture, and fails the check when
/// the gateway sends a request around the stub.
/// </summary>
/// <typeparam name="TFixture">The gateway package's fixture, created afresh for every check.</typeparam>
/// <remarks>
/// A gateway package's test project derives each gateway suite once per fixture, and xUnit runs the inherited checks,
/// each with the <c>Category</c> trait <c>Unit</c>. A failure names the rule it enforces: <c>Core BR-xx</c> for an
/// <c>ArturRios.Billing</c> business rule, <c>Kit …</c> for one of the kit's own.
/// </remarks>
[Trait("Category", "Unit")]
public abstract class GatewayConformanceSuite<TFixture> where TFixture : IPaymentGatewayFixture, new()
{
    /// <summary>The time every check's clock starts at: 2026-01-15 12:00:00 UTC.</summary>
    public static DateTimeOffset KitNow => CheckLifecycle.KitNow;

    /// <summary>
    /// Runs one check against a gateway under test built for it alone: a fresh fixture, fixed clock and log capture,
    /// and the fixture's settings under a fresh kit prefix.
    /// </summary>
    /// <param name="check">The check's body, which asserts the rule it names.</param>
    /// <returns>A task that completes when the check passes, and fails with the check's failure otherwise.</returns>
    /// <remarks>
    /// The check fails, before the gateway is built, when the declaration is invalid; when the fixture registers no
    /// gateway or its registration throws; and, whatever the body concluded, when the gateway sent a request through an
    /// <see cref="IHttpClientFactory"/> client that does not reach the stub.
    /// </remarks>
    protected async Task CheckAsync(Func<GatewayCheckContext, Task> check)
    {
        ArgumentNullException.ThrowIfNull(check);
        var fixture = new TFixture();
        CheckLifecycle.Validate(fixture.Capabilities?.Validate(), KitRules.GatewayDeclaration);

        var lifecycle = new CheckLifecycle();
        var settings = CheckLifecycle.Copy(fixture.Settings(lifecycle.Prefix));
        await using var services = lifecycle.Build(collection => fixture.Register(collection,
            name => settings.GetValueOrDefault(name), lifecycle.Prefix), KitRules.GatewayRegistration);
        var context = new GatewayCheckContext(fixture,
            CheckLifecycle.Resolve<IPaymentGateway>(services, KitRules.GatewayRegistration), lifecycle.Clock,
            lifecycle.Logs, lifecycle.Prefix, settings, services);

        await lifecycle.RunAsync(() => check(context));
    }

    /// <summary>Fails the check, naming the rule it enforces, what it expected and what happened.</summary>
    /// <param name="rule">The rule, such as <c>Core BR-31</c>.</param>
    /// <param name="expected">What the rule expects.</param>
    /// <param name="actual">What the gateway did.</param>
    protected static void Fail(string rule, string expected, string actual) =>
        throw CheckLifecycle.Failure(rule, expected, actual);
}
