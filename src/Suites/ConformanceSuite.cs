using Xunit;

namespace ArturRios.Billing.Testing;

/// <summary>
/// The base of every generic conformance suite. Each check runs through
/// <see cref="CheckAsync(Func{CheckContext, Task})"/>, which validates the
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
    public static DateTimeOffset KitNow => CheckLifecycle.KitNow;

    /// <summary>
    /// Runs one check against a provider under test built for it alone: a fresh fixture, fixed clock and log capture,
    /// and the fixture's settings under a fresh kit prefix, registered with <see cref="ReferenceProofOptions.Default"/>.
    /// </summary>
    /// <param name="check">The check's body, which asserts the rule it names.</param>
    /// <returns>A task that completes when the check passes, and fails with the check's failure otherwise.</returns>
    /// <remarks>
    /// The check fails, before the provider is built, when the capability declaration is invalid; when the fixture
    /// registers no provider or its registration throws; and, whatever the body concluded, when the provider sent a
    /// request through an <see cref="IHttpClientFactory"/> client that does not reach the stub.
    /// </remarks>
    protected Task CheckAsync(Func<CheckContext, Task> check) => CheckAsync(check, ReferenceProofOptions.Default);

    // The same check, with the provider under test registered with other reference proof options than the library's
    // defaults: the reference proof suite's, to see a provider sign and verify as it is told (core BR-07).
    private protected async Task CheckAsync(Func<CheckContext, Task> check, ReferenceProofOptions proofOptions)
    {
        ArgumentNullException.ThrowIfNull(check);
        var fixture = new TFixture();
        CheckLifecycle.Validate(fixture.Capabilities?.Validate(), KitRules.CapabilityDeclaration);

        var lifecycle = new CheckLifecycle();
        var settings = CheckLifecycle.Copy(fixture.Settings(lifecycle.Prefix, ConformanceCatalog.Default));
        await using var services = lifecycle.Build(collection => fixture.Register(collection,
            name => settings.GetValueOrDefault(name), lifecycle.Prefix, proofOptions),
            KitRules.Registration);
        var context = new CheckContext(fixture, CheckLifecycle.Resolve<IBillingProvider>(services, KitRules.Registration),
            lifecycle.Clock, lifecycle.Logs, lifecycle.Prefix, settings, services, proofOptions);

        await lifecycle.RunAsync(() => check(context));
    }

    /// <summary>Fails the check, naming the rule it enforces, what it expected and what happened.</summary>
    /// <param name="rule">The rule, such as <c>Core BR-01</c>.</param>
    /// <param name="expected">What the rule expects.</param>
    /// <param name="actual">What the provider did.</param>
    protected static void Fail(string rule, string expected, string actual) =>
        throw CheckLifecycle.Failure(rule, expected, actual);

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
        CheckLifecycle.RequireCatalogMapped(result, catalogCode);
    }
}
