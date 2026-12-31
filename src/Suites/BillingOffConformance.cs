using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ArturRios.Billing.Testing;

/// <summary>
/// The billing-off suite: an app that runs with billing off registers <c>ArturRios.Billing</c>'s
/// <see cref="NullBillingProvider"/>, which answers every operation Unavailable and reads every webhook Invalid, so
/// the app's billing code runs as if its provider were unreachable (core BR-25).
/// </summary>
/// <remarks>
/// <para>
/// It is concrete and needs no fixture (FR-NB-03): there is no provider package, stub, signer or setting to supply.
/// xUnit runs the checks of the test classes of a test project, so a test project runs this suite by deriving it
/// with an empty class, <c>public sealed class BillingOff : BillingOffConformance;</c>.
/// </para>
/// <para>
/// Every check registers billing off afresh with the library's own registration,
/// <see cref="NullBillingRegistration.AddNullBilling"/>, from no setting, into services like the ones the generic
/// suites register a provider into, and resolves the <see cref="IBillingProvider"/> an app would be given. It calls
/// it with checkout, subscription and customer ids, keys and a reference made for the check alone, and a checkout
/// that is a subscription checkout for the conformance catalog's plan, monthly and hosted. A check fails, naming
/// core BR-25 and the operation, when an operation answers anything but Unavailable or a webhook reads as anything
/// but Invalid, a call that throws included, and when billing off cannot be registered or registers no provider.
/// </para>
/// <para>
/// A check is held to what the checks of the generic suites are: it fails under the kit's BR-20 when billing off
/// sends a request through an <see cref="IHttpClientFactory"/> client, since there is no stub for one to reach;
/// and, once its body has passed, under the kit's BR-16 when a line billing off logged carries an id, a reference
/// or a key the check gave it, or a webhook body the check sent.
/// </para>
/// </remarks>
[Trait("Category", "Unit")]
public class BillingOffConformance
{
    private const string ReadWebhook = nameof(IBillingProvider.ReadWebhook);

    /// <summary>
    /// FR-NB-01: with billing off, every operation answers Unavailable: opening, reading and canceling a checkout,
    /// changing a subscription's plan and quantity, canceling it and reading whether it is canceled, opening the
    /// portal, and reading the prices (core BR-25).
    /// </summary>
    [Fact]
    public Task EveryOperationAnswersUnavailable() => CheckAsync(async off =>
    {
        foreach (var operation in ProviderDriver.Operations)
        {
            var expected = $"{operation} with billing off to answer Unavailable";
            var answer = await off.CallAsync(operation, expected);
            if (answer.Outcome != BillingOutcomes.Unavailable)
            {
                Fail(expected, $"it answered {answer}");
            }
        }
    });

    /// <summary>
    /// FR-NB-02: with billing off, every webhook reads as Invalid, whatever its headers and its body: with no header
    /// and with a signature header, each with an empty body, with an event's body and with a body that is no
    /// document (core BR-25).
    /// </summary>
    /// <remarks>
    /// The header and the bodies are the kit's own, since billing off has no provider whose webhooks it could be
    /// sent: a header named <c>Kit-Signature</c> that holds a time and a signature no secret made, and a JSON object
    /// with an event's id and type. Each is read at the check's time.
    /// </remarks>
    [Fact]
    public Task EveryWebhookReadsInvalid() => CheckAsync(off =>
    {
        var signature = new Dictionary<string, string>
        {
            ["Kit-Signature"] = $"t={off.Now.ToUnixTimeSeconds()},v1={off.Next("signature")}"
        };
        (string Description, IReadOnlyDictionary<string, string> Headers)[] headers =
        [
            ("no header", new Dictionary<string, string>()),
            ("a signature header", signature)
        ];
        (string Description, string Body)[] bodies =
        [
            ("an empty body", ""),
            ("an event's body", $$"""{"id":"{{off.Next("event")}}","type":"subscription.updated"}"""),
            ("a body that is no document", "kit: not a webhook {")
        ];
        foreach (var (sent, with) in headers)
        {
            foreach (var (what, body) in bodies)
            {
                var expected = $"{ReadWebhook} with billing off to read Invalid from a webhook with {sent} and {what}";
                var read = off.Read(with, body, expected);
                if (read is not WebhookReading.Invalid)
                {
                    Fail(expected, read is null
                        ? $"it answered {ProviderDriver.Described(read)}"
                        : $"it read {ProviderDriver.Described(read)}");
                }
            }
        }

        return Task.CompletedTask;
    });

    // What registers billing off for a check: the library's own registration. The kit's own tests register a billing
    // off that breaks the rule in its place, to see each check fail.
    private protected virtual void RegisterBillingOff(IServiceCollection services) => services.AddNullBilling();

    // Runs one check against billing off registered for it alone, into the services every check of the kit registers
    // into: a fresh log capture, clock and stubs-only guard, with sentinels and a log audit of its own.
    private async Task CheckAsync(Func<Driver, Task> check)
    {
        var lifecycle = new CheckLifecycle();
        await using var services = lifecycle.Build(RegisterBillingOff, ProviderRules.BillingOff,
            "billing off to register with no setting");
        var provider = CheckLifecycle.Resolve<IBillingProvider>(services, ProviderRules.BillingOff, "billing off");
        var sentinels = new Sentinels(lifecycle.Prefix[4..].ToLowerInvariant());
        var audit = new LogAudit(lifecycle.Logs, sentinels);
        await lifecycle.RunAsync(() => check(new Driver(provider, sentinels, audit, lifecycle.Clock)), audit.Verify,
            "every request to reach a stub, and billing off has none");
    }

    private static void Fail(string expected, string actual) =>
        throw CheckLifecycle.Failure(ProviderRules.BillingOff, expected, actual);

    /// <summary>
    /// Drives billing off for one check: calls each operation with ids, a key and a reference unique to the check, and
    /// reads the kit's webhooks, failing the check under core BR-25 when a call throws.
    /// </summary>
    private sealed class Driver(IBillingProvider provider, Sentinels sentinels, LogAudit audit, FixedClock clock)
    {
        /// <summary>The check's time.</summary>
        public DateTimeOffset Now => clock.GetUtcNow();

        /// <summary>A value no other check and no other call of this check uses: a sentinel when its kind is one.</summary>
        public string Next(string kind) => sentinels.Next(kind);

        /// <summary>Calls one operation as the kit does, with a key made for the call where it takes one.</summary>
        /// <param name="operation">The operation to call.</param>
        /// <param name="expected">What the check expects of the call, as a failure words it.</param>
        public async Task<ProviderAnswer> CallAsync(ProviderOperations operation, string expected)
        {
            var catalog = ConformanceCatalog.Default;
            var token = TestContext.Current.CancellationToken;
            try
            {
                using var call = audit.During(operation.ToString());
                switch (operation)
                {
                    case ProviderOperations.CreateCheckout:
                        return ProviderAnswer.Of(await provider.CreateCheckoutAsync(CheckoutRequest.ForSubscription(
                                catalog.PlanCode, catalog.PlanCycles[0], Next("reference"), CheckoutStyles.Hosted),
                            Next("key"), token));
                    case ProviderOperations.GetCheckoutState:
                        return ProviderAnswer.Of(await provider.GetCheckoutStateAsync(Next("checkout"), token));
                    case ProviderOperations.CancelCheckout:
                        return ProviderAnswer.Of(
                            await provider.CancelCheckoutAsync(Next("checkout"), Next("key"), token));
                    case ProviderOperations.ChangePlan:
                        return ProviderAnswer.Of(await provider.ChangePlanAsync(Next("subscription"),
                            catalog.PlanCode, catalog.PlanCycles[0], Next("key"), token));
                    case ProviderOperations.ChangeQuantity:
                        return ProviderAnswer.Of(
                            await provider.ChangeQuantityAsync(Next("subscription"), 2, Next("key"), token));
                    case ProviderOperations.CancelSubscription:
                        return ProviderAnswer.Of(await provider.CancelSubscriptionAsync(Next("subscription"),
                            SubscriptionCancellationTimings.Immediately, Next("key"), token));
                    case ProviderOperations.GetSubscriptionState:
                        return ProviderAnswer.Of(await provider.GetSubscriptionStateAsync(Next("subscription"), token));
                    case ProviderOperations.CreatePortalSession:
                        return ProviderAnswer.Of(await provider.CreatePortalSessionAsync(Next("customer"), null, token));
                    default:
                        // GetPrices: the operations the checks list leave no other.
                        return ProviderAnswer.Of(await provider.GetPricesAsync(token));
                }
            }
            catch (Exception exception)
            {
                throw CheckLifecycle.Failure(ProviderRules.BillingOff, expected,
                    $"it threw {exception.GetType().Name}: {exception.Message}");
            }
        }

        /// <summary>Reads a webhook at the check's time.</summary>
        /// <param name="headers">The request's headers.</param>
        /// <param name="body">The request's raw body.</param>
        /// <param name="expected">What the check expects of the reading, as a failure words it.</param>
        public WebhookReading Read(IReadOnlyDictionary<string, string> headers, string body, string expected)
        {
            audit.Sent(body);
            try
            {
                using var call = audit.During(ReadWebhook);
                return provider.ReadWebhook(headers, body, Now);
            }
            catch (Exception exception)
            {
                throw CheckLifecycle.Failure(ProviderRules.BillingOff, expected,
                    $"it threw {exception.GetType().Name}: {exception.Message}");
            }
        }
    }
}
