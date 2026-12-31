using System.Collections;
using System.Diagnostics;
using Xunit.Sdk;

namespace ArturRios.Billing.Testing;

/// <summary>A billing result of any value type, as the checks compare and report it.</summary>
internal sealed record ProviderAnswer(BillingOutcomes Outcome, object? Value, string? ErrorCode)
{
    public static ProviderAnswer Of<T>(BillingResult<T> result) => new(result.Outcome, result.Value, result.ErrorCode);

    public override string ToString() => Outcome switch
    {
        BillingOutcomes.Ok => $"Ok with {Described(Value)}",
        BillingOutcomes.Rejected => $"Rejected with {ErrorCode ?? "no error code"}",
        _ => "Unavailable"
    };

    // A value is reported by what it is, never by what it holds: a session's address or secret stays out of a failure.
    private static string Described(object? value) => value switch
    {
        null => "no value",
        bool flag => flag ? "true" : "false",
        Enum state => state.ToString(),
        IEnumerable and not string => "a list",
        _ => $"a {value.GetType().Name}"
    };
}

/// <summary>
/// Drives the provider under test for one check: calls each operation with ids, keys and references unique to the
/// check, programs the stub just before each call, and turns each answer into a <see cref="ProviderAnswer"/>, failing
/// the check, under core BR-01 and naming the operation, when the provider throws.
/// </summary>
internal sealed class ProviderDriver
{
    /// <summary>Every operation that reaches the provider's API.</summary>
    public static readonly IReadOnlyList<ProviderOperations> Operations = Enum.GetValues<ProviderOperations>();

    /// <summary>The operations that create or change something, each taking an idempotency key (core BR-47).</summary>
    public static readonly IReadOnlyList<ProviderOperations> KeyedOperations =
    [
        ProviderOperations.CreateCheckout, ProviderOperations.CancelCheckout, ProviderOperations.ChangePlan,
        ProviderOperations.ChangeQuantity, ProviderOperations.CancelSubscription
    ];

    private readonly CheckContext _check;
    private readonly string _suffix;
    private int _next;

    public ProviderDriver(CheckContext check)
    {
        _check = check;
        _suffix = check.Prefix[4..].ToLowerInvariant();
        Style = check.Capabilities.Styles.Order().First();
    }

    /// <summary>The style the kit opens its checkouts in: the first the declaration lists, Hosted before Embedded.</summary>
    public CheckoutStyles Style { get; }

    /// <summary>The provider error code the kit programs client errors with, unique to the check.</summary>
    public string ErrorCode => $"kit_refused_{_suffix}";

    public IBillingProviderStub Stub => _check.Stub;

    /// <summary>A value of a kind (an id, a key, a reference) no other check and no other call of this check uses.</summary>
    public string Next(string kind) => $"kit_{kind}_{_suffix}_{++_next}";

    /// <summary>The calls the stub received after <paramref name="mark"/> calls.</summary>
    public IReadOnlyList<StubCall> Since(int mark) => [.. Stub.Calls.Skip(mark)];

    /// <summary>What a stub does for an answer, worded to follow "when the stub".</summary>
    public static string Described(StubAnswer answer) => answer.Kind switch
    {
        StubAnswerKinds.Ok => "answers Ok",
        StubAnswerKinds.ClientError => $"answers a client error with {answer.ErrorCode}",
        StubAnswerKinds.ServerError => "answers a server error",
        StubAnswerKinds.Timeout => "times out",
        StubAnswerKinds.NetworkFailure => "fails at the network",
        StubAnswerKinds.NotWhatWasAsked => "answers something that is not what was asked",
        _ => $"reports the status '{answer.RawStatus}'"
    };

    /// <summary>
    /// The checkout the kit opens: a subscription to the catalog plan, monthly, for one seat, with a reference made for
    /// it, in <paramref name="style"/> or, when none is given, in <see cref="Style"/>.
    /// </summary>
    public CheckoutRequest Subscription(CheckoutStyles? style = null) => CheckoutRequest.ForSubscription(
        _check.Catalog.PlanCode, _check.Catalog.PlanCycles[0], Next("reference"), style ?? Style);

    /// <summary>
    /// Opens a checkout with a key made for the call. It fails the check under core BR-01 when the call throws, and
    /// naming the catalog code when the provider refuses the catalog plan as one its settings do not map.
    /// </summary>
    /// <param name="request">The checkout to open.</param>
    /// <param name="circumstance">When the call is made, as a failure words it: "when the stub answers Ok".</param>
    public Task<ProviderAnswer> OpenAsync(CheckoutRequest request, string circumstance) =>
        OpenAsync(request, Next("key"), circumstance);

    /// <summary>Programs the stub to <paramref name="answer"/> the operation's next call, and calls it with a fresh key.</summary>
    public Task<ProviderAnswer> RunAsync(ProviderOperations operation, StubAnswer answer)
    {
        Stub.Answer(operation, answer);
        return CallAsync(operation, Next("key"), $"when the stub {Described(answer)}");
    }

    /// <summary>
    /// Calls one operation as the kit does: a subscription checkout for the catalog plan in a declared style, ids made
    /// for the call, and <paramref name="idempotencyKey"/> where the operation takes one. It fails the check under core
    /// BR-01 when the call throws, and naming the catalog code when the provider says its settings do not map the plan.
    /// </summary>
    /// <param name="operation">The operation to call.</param>
    /// <param name="idempotencyKey">The key a creating or changing operation is given; a reading one ignores it.</param>
    /// <param name="circumstance">When the call is made, as a failure words it: "when the stub times out".</param>
    public async Task<ProviderAnswer> CallAsync(ProviderOperations operation, string idempotencyKey,
        string circumstance)
    {
        if (!Operations.Contains(operation))
        {
            throw new UnreachableException($"{operation} is not an operation the kit calls.");
        }

        var provider = _check.Provider;
        var plan = _check.Catalog.PlanCode;
        var cycle = _check.Catalog.PlanCycles[0];
        var token = _check.CancellationToken;
        try
        {
            switch (operation)
            {
                case ProviderOperations.CreateCheckout:
                    return await OpenAsync(Subscription(), idempotencyKey, circumstance);
                case ProviderOperations.GetCheckoutState:
                    return ProviderAnswer.Of(await provider.GetCheckoutStateAsync(Next("checkout"), token));
                case ProviderOperations.CancelCheckout:
                    return ProviderAnswer.Of(
                        await provider.CancelCheckoutAsync(Next("checkout"), idempotencyKey, token));
                case ProviderOperations.ChangePlan:
                    return Mapped(await provider.ChangePlanAsync(Next("subscription"), plan, cycle, idempotencyKey,
                        token));
                case ProviderOperations.ChangeQuantity:
                    return ProviderAnswer.Of(
                        await provider.ChangeQuantityAsync(Next("subscription"), 2, idempotencyKey, token));
                case ProviderOperations.CancelSubscription:
                    return ProviderAnswer.Of(await provider.CancelSubscriptionAsync(Next("subscription"),
                        SubscriptionCancellationTimings.Immediately, idempotencyKey, token));
                case ProviderOperations.GetSubscriptionState:
                    return ProviderAnswer.Of(await provider.GetSubscriptionStateAsync(Next("subscription"), token));
                case ProviderOperations.CreatePortalSession:
                    return ProviderAnswer.Of(await provider.CreatePortalSessionAsync(Next("customer"), null, token));
                default:
                    // GetPrices: the guard above leaves no other operation.
                    return ProviderAnswer.Of(await provider.GetPricesAsync(token));
            }
        }
        catch (Exception exception) when (exception is not FailException)
        {
            throw CheckLifecycle.Failure(ProviderRules.Result, $"{operation} to answer a billing result {circumstance}",
                $"it threw {exception.GetType().Name}: {exception.Message}");
        }

        ProviderAnswer Mapped<T>(BillingResult<T> result)
        {
            CheckLifecycle.RequireCatalogMapped(result, plan);
            return ProviderAnswer.Of(result);
        }
    }

    private async Task<ProviderAnswer> OpenAsync(CheckoutRequest request, string idempotencyKey, string circumstance)
    {
        BillingResult<CheckoutSession> result;
        try
        {
            result = await _check.Provider.CreateCheckoutAsync(request, idempotencyKey, _check.CancellationToken);
        }
        catch (Exception exception)
        {
            throw CheckLifecycle.Failure(ProviderRules.Result,
                $"{ProviderOperations.CreateCheckout} to answer a billing result {circumstance}",
                $"it threw {exception.GetType().Name}: {exception.Message}");
        }

        // Only the catalog's own plan must be mapped: a check may ask for a code of its own, to see it refused.
        if (request.Kind == CheckoutKinds.Subscription && request.Code == _check.Catalog.PlanCode &&
            result is { Outcome: BillingOutcomes.Rejected, ErrorCode: BillingErrorCodes.UnknownPlan })
        {
            CheckLifecycle.RequireCatalogMapped(result, request.Code);
        }

        return ProviderAnswer.Of(result);
    }
}
