using Microsoft.Extensions.Logging;

namespace ArturRios.Billing.Testing.Tests.Fakes;

/// <summary>
/// A provider that keeps the contract, served by <see cref="FakeStub"/>: a client error is Rejected with its code
/// (Unavailable when it refuses the read of a subscription), a server error, timeout, network failure or answer that is
/// not what was asked is Unavailable, a missing or over-long idempotency key is refused before any call, a key reaches
/// the stub unchanged, and nothing throws. Given a <see cref="ProviderBreaks"/>, it breaks exactly that rule.
/// When given an API client, reading prices also calls it, as a provider whose requests go over HTTP does.
/// </summary>
public sealed class FakeBillingProvider(
    string name,
    FakeStub stub,
    PlanMap plans,
    ILogger<FakeBillingProvider> logger,
    HttpClient? api = null,
    ProviderBreaks breaks = ProviderBreaks.Nothing) : IBillingProvider
{
    /// <summary>The expiry of every checkout the fake cannot cancel.</summary>
    public static readonly DateTimeOffset CheckoutExpiry = new(2026, 1, 16, 12, 0, 0, TimeSpan.Zero);

    public string Name => name;

    public Task<BillingResult<CheckoutSession>> CreateCheckoutAsync(CheckoutRequest request, string idempotencyKey,
        CancellationToken cancellationToken) =>
        Task.FromResult(ServeKeyed(new StubCall(ProviderOperations.CreateCheckout), idempotencyKey,
            _ => CheckoutSession.Hosted("cs_fake", new Uri("https://checkout.fake.invalid/cs_fake"))));

    public Task<BillingResult<CheckoutStatus>> GetCheckoutStateAsync(string checkoutId,
        CancellationToken cancellationToken) =>
        Task.FromResult(Serve(new StubCall(ProviderOperations.GetCheckoutState),
            answer => new CheckoutStatus(CheckoutStates.Open, answer.RawStatus ?? "open")));

    public Task<BillingResult<CheckoutCancellation>> CancelCheckoutAsync(string checkoutId, string idempotencyKey,
        CancellationToken cancellationToken) =>
        Task.FromResult(ServeKeyed(new StubCall(ProviderOperations.CancelCheckout), idempotencyKey,
            answer => breaks == ProviderBreaks.CannotCancelCheckout
                ? new CheckoutCancellation(CheckoutCancellationStates.NotCancelable,
                    answer.ExpiresAt ?? CheckoutExpiry)
                : new CheckoutCancellation(CheckoutCancellationStates.Canceled),
            sendsKey: breaks != ProviderBreaks.CannotCancelCheckout));

    public Task<BillingResult<bool>> ChangePlanAsync(string subscriptionId, string planCode, BillingCycles cycle,
        string idempotencyKey, CancellationToken cancellationToken) =>
        Task.FromResult(ServeKeyed(new StubCall(ProviderOperations.ChangePlan), idempotencyKey, _ => Changed(),
            refusal: plans.IdFor(planCode, cycle) is null ? BillingErrorCodes.UnknownPlan : null));

    public Task<BillingResult<bool>> ChangeQuantityAsync(string subscriptionId, int quantity, string idempotencyKey,
        CancellationToken cancellationToken) =>
        Task.FromResult(breaks == ProviderBreaks.AnswersQuantityChangesLocally
            ? BillingResult<bool>.Ok(true)
            : ServeKeyed(new StubCall(ProviderOperations.ChangeQuantity), idempotencyKey, _ => Changed()));

    public Task<BillingResult<bool>> CancelSubscriptionAsync(string subscriptionId,
        SubscriptionCancellationTimings timing, string idempotencyKey, CancellationToken cancellationToken) =>
        Task.FromResult(ServeKeyed(new StubCall(ProviderOperations.CancelSubscription) { CancellationTiming = timing },
            idempotencyKey, _ => Changed()));

    public Task<BillingResult<SubscriptionCancellationStates>> GetSubscriptionStateAsync(string subscriptionId,
        CancellationToken cancellationToken) =>
        Task.FromResult(Serve(new StubCall(ProviderOperations.GetSubscriptionState),
            _ => breaks == ProviderBreaks.AnswersAnUndefinedSubscriptionState
                ? (SubscriptionCancellationStates)7
                : SubscriptionCancellationStates.NotCanceled));

    public Task<BillingResult<Uri>> CreatePortalSessionAsync(string customerId, string? subscriptionId,
        CancellationToken cancellationToken) =>
        Task.FromResult(Serve(new StubCall(ProviderOperations.CreatePortalSession),
            _ => new Uri("https://portal.fake.invalid/session")));

    public async Task<BillingResult<IReadOnlyList<Price>>> GetPricesAsync(CancellationToken cancellationToken)
    {
        if (api is not null)
        {
            try
            {
                using var response = await api.GetAsync(new Uri("https://api.fake.invalid/v1/prices"),
                    cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    return BillingResult<IReadOnlyList<Price>>.Unavailable();
                }
            }
            catch (HttpRequestException)
            {
                return BillingResult<IReadOnlyList<Price>>.Unavailable();
            }
        }

        return Serve<IReadOnlyList<Price>>(new StubCall(ProviderOperations.GetPrices),
            _ => [new Price("kit-product", null, [new PriceAmount(1990, "BRL")])]);
    }

    public WebhookReading ReadWebhook(IReadOnlyDictionary<string, string> headers, string body,
        DateTimeOffset now) => WebhookReading.Invalid.Instance;

    private bool Changed() => breaks != ProviderBreaks.AnswersFalseToChanges;

    // A creating or changing call: the key is checked before anything else, a request the library refuses never
    // reaches the stub, and the key is sent unchanged.
    private BillingResult<T> ServeKeyed<T>(StubCall call, string idempotencyKey, Func<StubAnswer, T> ok,
        bool sendsKey = true, string? refusal = null)
    {
        var keyRefused = breaks switch
        {
            ProviderBreaks.SkipsKeyValidation => null,
            ProviderBreaks.AcceptsA256CharacterKey when idempotencyKey.Length == IdempotencyKeys.MaxLength + 1 => null,
            _ => IdempotencyKeys.Validate(idempotencyKey)
        };
        if (keyRefused is not null)
        {
            if (breaks == ProviderBreaks.CallsBeforeValidatingKeys)
            {
                stub.Serve(call);
            }

            return BillingResult<T>.Rejected(keyRefused);
        }

        if (refusal is not null)
        {
            return BillingResult<T>.Rejected(refusal);
        }

        var sent = breaks switch
        {
            ProviderBreaks.RewritesKeys => $"{idempotencyKey}-rewritten",
            ProviderBreaks.SendsNoKeys => null,
            _ => sendsKey ? idempotencyKey : null
        };
        return Serve(call with { IdempotencyKey = sent }, ok);
    }

    private BillingResult<T> Serve<T>(StubCall call, Func<StubAnswer, T> ok)
    {
        logger.LogDebug("Serving {Operation}", call.Operation);
        var answer = stub.Serve(call);
        return answer.Kind switch
        {
            StubAnswerKinds.Ok or StubAnswerKinds.Status => breaks switch
            {
                ProviderBreaks.OkWithoutValue => BillingResult<T>.Ok(default!),
                ProviderBreaks.OkAsUnavailable => BillingResult<T>.Unavailable(),
                _ => BillingResult<T>.Ok(ok(answer))
            },
            StubAnswerKinds.ClientError => Refused(call.Operation, answer, ok),
            StubAnswerKinds.ServerError when breaks == ProviderBreaks.ThrowsOnServerError =>
                throw new HttpRequestException("The fake provider's API answered 500."),
            StubAnswerKinds.ServerError when breaks == ProviderBreaks.ServerErrorAsRejected =>
                BillingResult<T>.Rejected("fake_server_error"),
            StubAnswerKinds.Timeout when breaks == ProviderBreaks.PortalThrowsOnTimeout &&
                                         call.Operation == ProviderOperations.CreatePortalSession =>
                throw new TaskCanceledException("The fake provider's API did not answer in time."),
            StubAnswerKinds.Timeout when breaks == ProviderBreaks.TimeoutAsRejected =>
                BillingResult<T>.Rejected("fake_timeout"),
            StubAnswerKinds.NetworkFailure when breaks == ProviderBreaks.NetworkFailureAsRejected =>
                BillingResult<T>.Rejected("fake_unreachable"),
            StubAnswerKinds.NotWhatWasAsked when breaks == ProviderBreaks.ThrowsOnUnexpectedAnswer =>
                throw new FormatException("The fake provider could not read its API's answer."),
            StubAnswerKinds.NotWhatWasAsked when breaks == ProviderBreaks.UnexpectedAnswerAsOk =>
                BillingResult<T>.Ok(ok(answer)),
            _ => BillingResult<T>.Unavailable()
        };
    }

    // A refusal is the provider's word on the request, except on the read of a subscription: one that cannot be read
    // is never reported as refused or canceled (core BR-13).
    private BillingResult<T> Refused<T>(ProviderOperations operation, StubAnswer answer, Func<StubAnswer, T> ok)
    {
        if (operation == ProviderOperations.GetSubscriptionState)
        {
            return breaks switch
            {
                ProviderBreaks.RejectsUnreadableSubscription => BillingResult<T>.Rejected(answer.ErrorCode),
                ProviderBreaks.ReadsRefusedSubscriptionAsOk => BillingResult<T>.Ok(ok(answer)),
                _ => BillingResult<T>.Unavailable()
            };
        }

        return breaks switch
        {
            ProviderBreaks.RejectsWithoutCode => BillingResult<T>.Rejected(null),
            ProviderBreaks.RejectsWithAnotherCode => BillingResult<T>.Rejected("fake_other_code"),
            ProviderBreaks.ClientErrorAsUnavailable => BillingResult<T>.Unavailable(),
            _ => BillingResult<T>.Rejected(answer.ErrorCode)
        };
    }
}
