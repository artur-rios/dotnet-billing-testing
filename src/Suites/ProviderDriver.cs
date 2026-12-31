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
/// the check, under core BR-01 and naming the operation, when the provider throws. It also sends the provider the
/// kit's webhooks: bodies the stub builds, or the check gives, signed by the fixture's signer and read at the check's
/// time.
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

    public ProviderDriver(CheckContext check)
    {
        _check = check;
        Style = check.Capabilities.Styles.Order().First();
    }

    /// <summary>The style the kit opens its checkouts in: the first the declaration lists, Hosted before Embedded.</summary>
    public CheckoutStyles Style { get; }

    /// <summary>The provider error code the kit programs client errors with, unique to the check.</summary>
    public string ErrorCode => $"kit_refused_{_check.Sentinels.Tag}";

    public IBillingProviderStub Stub => _check.Stub;

    /// <summary>
    /// A value of a kind no other check and no other call of this check uses. A <c>customer</c>, <c>subscription</c>
    /// or <c>checkout</c> id, a <c>reference</c>, a <c>key</c> and a <c>secret</c> are sentinels of the check, which
    /// no log line may carry (the kit's BR-16); a value of any other kind (an event id, a status, a plan code) is not.
    /// </summary>
    public string Next(string kind) => _check.Sentinels.Next(kind);

    /// <summary>The calls the stub received after <paramref name="mark"/> calls.</summary>
    public IReadOnlyList<StubCall> Since(int mark) => [.. Stub.Calls.Skip(mark)];

    /// <summary>The check's time: when the kit's events happen, and when it signs and reads them.</summary>
    public DateTimeOffset Now => _check.Clock.GetUtcNow();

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

    /// <summary>What reading a webhook found, worded to follow "it read".</summary>
    public static string Described(WebhookReading? reading) => reading switch
    {
        WebhookReading.Invalid => "Invalid",
        WebhookReading.Unreadable => "Unreadable",
        WebhookReading.Event { BillingEvent.Subscription: { } subscription } =>
            $"a subscription in the state {subscription.State} with the raw status '{subscription.RawStatus}'",
        WebhookReading.Event { BillingEvent.Purchase: not null } => "an event about a purchase",
        WebhookReading.Event => "an event about no subscription",
        _ => "no reading"
    };

    /// <summary>
    /// The checkout the kit opens: a subscription to the catalog plan, monthly, for one seat, with a reference made for
    /// it, in <paramref name="style"/> or, when none is given, in <see cref="Style"/>.
    /// </summary>
    public CheckoutRequest Subscription(CheckoutStyles? style = null) => CheckoutRequest.ForSubscription(
        _check.Catalog.PlanCode, _check.Catalog.PlanCycles[0], Next("reference"), style ?? Style);

    /// <summary>
    /// The one-off checkout the kit opens: a purchase of one unit of the catalog product, with a reference made for
    /// it, in <paramref name="style"/> or, when none is given, in <see cref="Style"/>.
    /// </summary>
    public CheckoutRequest Purchase(CheckoutStyles? style = null) => CheckoutRequest.ForPurchase(
        _check.Catalog.ProductCode, Next("reference"), style ?? Style);

    /// <summary>
    /// The proof of a reference as the provider under test must make and take it: the library's own, under the
    /// fixture's webhook secret and the label of the options the fixture was registered with.
    /// </summary>
    public string Proof(string reference) =>
        ReferenceProof.Sign(reference, _check.Fixture.WebhookSecret, _check.ProofOptions);

    /// <summary>
    /// Opens a checkout with a key made for the call. It fails the check under core BR-01 when the call throws, and
    /// naming the catalog code when the provider refuses the catalog plan or the catalog product as one its settings
    /// do not map.
    /// </summary>
    /// <param name="request">The checkout to open.</param>
    /// <param name="circumstance">When the call is made, as a failure words it: "when the stub answers Ok".</param>
    public Task<ProviderAnswer> OpenAsync(CheckoutRequest request, string circumstance) =>
        OpenAsync(request, Next("key"), circumstance);

    /// <summary>
    /// The event the kit asks the stub to build: about a subscription to the catalog plan, monthly, in
    /// <paramref name="rawStatus"/>, with an event id and a subscription id made for it, happening at <see cref="Now"/>
    /// (<c>with { … }</c> to vary it).
    /// </summary>
    public StubSubscriptionEvent SubscriptionEvent(string rawStatus) =>
        new(Next("event"), Next("subscription"), rawStatus, Now)
        {
            PlanCode = _check.Catalog.PlanCode,
            Cycle = _check.Catalog.PlanCycles[0]
        };

    /// <summary>
    /// The status of an event whose check is not about the status: a declared one whose state is Active, else the
    /// first that is not Canceled, else the first the declaration lists, else one of the kit's own.
    /// </summary>
    public string TypicalStatus() => _check.Capabilities.SubscriptionStatuses
        .OrderBy(status => status.State switch
        {
            SubscriptionStates.Active => 0,
            SubscriptionStates.Canceled => 2,
            _ => 1
        })
        .Select(status => status.RawStatus)
        .FirstOrDefault() ?? Next("status");

    /// <summary>
    /// Has the stub build the body of <paramref name="sent"/>, signs it with the fixture's signer at <see cref="Now"/>
    /// and reads it with the provider at that time.
    /// </summary>
    /// <param name="sent">The event to send.</param>
    /// <param name="circumstance">What is read, as a failure words it: "for a signed subscription event".</param>
    public WebhookReading ReadSigned(StubSubscriptionEvent sent, string circumstance) =>
        ReadSigned(Stub.SubscriptionEventBody(sent), circumstance);

    /// <summary>
    /// The purchase event the kit asks the stub to build: about a one-off purchase of the catalog product, with an
    /// event id and a purchase id made for it, happening at <see cref="Now"/>.
    /// </summary>
    public StubPurchaseEvent PurchaseEvent() =>
        new(Next("event"), Next("purchase"), _check.Catalog.ProductCode, Now);

    /// <summary>
    /// Has the stub build the body of <paramref name="sent"/>, signs it with the fixture's signer at <see cref="Now"/>
    /// and reads it with the provider at that time.
    /// </summary>
    /// <param name="sent">The event to send.</param>
    /// <param name="circumstance">What is read, as a failure words it: "for a signed purchase event".</param>
    public WebhookReading ReadSigned(StubPurchaseEvent sent, string circumstance) =>
        ReadSigned(Stub.PurchaseEventBody(sent), circumstance);

    /// <summary>
    /// Signs a body with the fixture's signer at <paramref name="signedAt"/> or, when none is given, at
    /// <see cref="Now"/>, and reads it with the provider at <see cref="Now"/>.
    /// </summary>
    /// <param name="body">The raw body to sign and send.</param>
    /// <param name="circumstance">What is read, as a failure words it: "for a signed subscription event".</param>
    /// <param name="signedAt">The time the signer is given, when it is not the time the provider is told it is.</param>
    public WebhookReading ReadSigned(string body, string circumstance, DateTimeOffset? signedAt = null) =>
        Read(_check.Signer.Sign(body, signedAt ?? Now), body, Now, circumstance);

    /// <summary>
    /// Reads a webhook with the provider. It fails the check under core BR-01, naming <c>ReadWebhook</c>, when the
    /// reading throws.
    /// </summary>
    /// <param name="headers">The request's headers, as the kit sends them.</param>
    /// <param name="body">The request's raw body.</param>
    /// <param name="now">The time the provider is told it is.</param>
    /// <param name="circumstance">What is read, as a failure words it: "for a signed subscription event".</param>
    public WebhookReading Read(IReadOnlyDictionary<string, string> headers, string body, DateTimeOffset now,
        string circumstance)
    {
        _check.Audit.Sent(body);
        try
        {
            using var call = _check.Audit.During(nameof(IBillingProvider.ReadWebhook));
            return _check.Provider.ReadWebhook(headers, body, now);
        }
        catch (Exception exception)
        {
            throw CheckLifecycle.Failure(ProviderRules.Result,
                $"{nameof(IBillingProvider.ReadWebhook)} to answer a reading {circumstance}",
                $"it threw {exception.GetType().Name}: {exception.Message}");
        }
    }

    /// <summary>
    /// Asks for a change of plan, of a subscription and with a key made for the call. The plan code is the check's
    /// to choose, so a refusal of it as unknown is the provider's answer, never the catalog's fault.
    /// </summary>
    /// <param name="planCode">The plan code to move to.</param>
    /// <param name="cycle">The cycle to move to.</param>
    /// <param name="circumstance">When the call is made, as a failure words it.</param>
    public Task<ProviderAnswer> ChangePlanAsync(string planCode, BillingCycles cycle, string circumstance) =>
        AnsweredAsync(ProviderOperations.ChangePlan, circumstance, () => _check.Provider.ChangePlanAsync(
            Next("subscription"), planCode, cycle, Next("key"), _check.CancellationToken));

    /// <summary>Asks for a change of quantity, of a subscription and with a key made for the call.</summary>
    /// <param name="quantity">The number of seats to change to.</param>
    /// <param name="circumstance">When the call is made, as a failure words it.</param>
    public Task<ProviderAnswer> ChangeQuantityAsync(int quantity, string circumstance) =>
        AnsweredAsync(ProviderOperations.ChangeQuantity, circumstance, () => _check.Provider.ChangeQuantityAsync(
            Next("subscription"), quantity, Next("key"), _check.CancellationToken));

    /// <summary>Asks for a cancellation, of a subscription and with a key made for the call.</summary>
    /// <param name="timing">When the cancellation is to take effect.</param>
    /// <param name="circumstance">When the call is made, as a failure words it.</param>
    public Task<ProviderAnswer> CancelSubscriptionAsync(SubscriptionCancellationTimings timing, string circumstance) =>
        AnsweredAsync(ProviderOperations.CancelSubscription, circumstance, () =>
            _check.Provider.CancelSubscriptionAsync(Next("subscription"), timing, Next("key"),
                _check.CancellationToken));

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
            using var call = _check.Audit.During(operation.ToString());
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

    // One call of the check's own making: its answer, or the check's failure under core BR-01 when it throws.
    private async Task<ProviderAnswer> AnsweredAsync<T>(ProviderOperations operation, string circumstance,
        Func<Task<BillingResult<T>>> call)
    {
        try
        {
            using var made = _check.Audit.During(operation.ToString());
            return ProviderAnswer.Of(await call());
        }
        catch (Exception exception)
        {
            throw CheckLifecycle.Failure(ProviderRules.Result, $"{operation} to answer a billing result {circumstance}",
                $"it threw {exception.GetType().Name}: {exception.Message}");
        }
    }

    private async Task<ProviderAnswer> OpenAsync(CheckoutRequest request, string idempotencyKey, string circumstance)
    {
        BillingResult<CheckoutSession> result;
        try
        {
            using var call = _check.Audit.During(nameof(ProviderOperations.CreateCheckout));
            result = await _check.Provider.CreateCheckoutAsync(request, idempotencyKey, _check.CancellationToken);
        }
        catch (Exception exception)
        {
            throw CheckLifecycle.Failure(ProviderRules.Result,
                $"{ProviderOperations.CreateCheckout} to answer a billing result {circumstance}",
                $"it threw {exception.GetType().Name}: {exception.Message}");
        }

        // Only the catalog's own plan and product must be mapped: a check may ask for a code of its own, to see it
        // refused.
        var mapped = request.Kind == CheckoutKinds.Subscription
            ? (Code: _check.Catalog.PlanCode, Refusal: BillingErrorCodes.UnknownPlan)
            : (Code: _check.Catalog.ProductCode, Refusal: BillingErrorCodes.UnknownProduct);
        if (request.Code == mapped.Code && result.Outcome == BillingOutcomes.Rejected &&
            result.ErrorCode == mapped.Refusal)
        {
            CheckLifecycle.RequireCatalogMapped(result, request.Code);
        }

        return ProviderAnswer.Of(result);
    }
}
