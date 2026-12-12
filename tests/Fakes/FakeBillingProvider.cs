using Microsoft.Extensions.Logging;

namespace ArturRios.Billing.Testing.Tests.Fakes;

/// <summary>
/// A provider that keeps the contract, served by <see cref="FakeStub"/>: a client error is Rejected with its code, a
/// server error, timeout, network failure or answer that is not what was asked is Unavailable, and nothing throws.
/// When given an API client, reading prices also calls it, as a provider whose requests go over HTTP does.
/// </summary>
public sealed class FakeBillingProvider(
    string name,
    FakeStub stub,
    PlanMap plans,
    ILogger<FakeBillingProvider> logger,
    HttpClient? api = null) : IBillingProvider
{
    public string Name => name;

    public Task<BillingResult<CheckoutSession>> CreateCheckoutAsync(CheckoutRequest request, string idempotencyKey,
        CancellationToken cancellationToken) =>
        Task.FromResult(Serve(new StubCall(ProviderOperations.CreateCheckout) { IdempotencyKey = idempotencyKey },
            _ => CheckoutSession.Hosted("cs_fake", new Uri("https://checkout.fake.invalid/cs_fake"))));

    public Task<BillingResult<CheckoutStatus>> GetCheckoutStateAsync(string checkoutId,
        CancellationToken cancellationToken) =>
        Task.FromResult(Serve(new StubCall(ProviderOperations.GetCheckoutState),
            answer => new CheckoutStatus(CheckoutStates.Open, answer.RawStatus ?? "open")));

    public Task<BillingResult<CheckoutCancellation>> CancelCheckoutAsync(string checkoutId, string idempotencyKey,
        CancellationToken cancellationToken) =>
        Task.FromResult(Serve(new StubCall(ProviderOperations.CancelCheckout) { IdempotencyKey = idempotencyKey },
            _ => new CheckoutCancellation(CheckoutCancellationStates.Canceled)));

    public Task<BillingResult<bool>> ChangePlanAsync(string subscriptionId, string planCode, BillingCycles cycle,
        string idempotencyKey, CancellationToken cancellationToken) =>
        Task.FromResult(plans.IdFor(planCode, cycle) is null
            ? BillingResult<bool>.Rejected(BillingErrorCodes.UnknownPlan)
            : Serve(new StubCall(ProviderOperations.ChangePlan) { IdempotencyKey = idempotencyKey }, _ => true));

    public Task<BillingResult<bool>> ChangeQuantityAsync(string subscriptionId, int quantity, string idempotencyKey,
        CancellationToken cancellationToken) =>
        Task.FromResult(Serve(new StubCall(ProviderOperations.ChangeQuantity) { IdempotencyKey = idempotencyKey },
            _ => true));

    public Task<BillingResult<bool>> CancelSubscriptionAsync(string subscriptionId,
        SubscriptionCancellationTimings timing, string idempotencyKey, CancellationToken cancellationToken) =>
        Task.FromResult(Serve(new StubCall(ProviderOperations.CancelSubscription)
        {
            IdempotencyKey = idempotencyKey,
            CancellationTiming = timing
        }, _ => true));

    public Task<BillingResult<SubscriptionCancellationStates>> GetSubscriptionStateAsync(string subscriptionId,
        CancellationToken cancellationToken) =>
        Task.FromResult(Serve(new StubCall(ProviderOperations.GetSubscriptionState),
            _ => SubscriptionCancellationStates.NotCanceled));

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

    private BillingResult<T> Serve<T>(StubCall call, Func<StubAnswer, T> ok)
    {
        logger.LogDebug("Serving {Operation}", call.Operation);
        var answer = stub.Serve(call);
        return answer.Kind switch
        {
            StubAnswerKinds.Ok or StubAnswerKinds.Status => BillingResult<T>.Ok(ok(answer)),
            StubAnswerKinds.ClientError => BillingResult<T>.Rejected(answer.ErrorCode),
            _ => BillingResult<T>.Unavailable()
        };
    }
}
