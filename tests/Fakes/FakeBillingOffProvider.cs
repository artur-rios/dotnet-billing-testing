using Microsoft.Extensions.Logging;

namespace ArturRios.Billing.Testing.Tests.Fakes;

/// <summary>
/// The fake package's billing off: a provider that answers every call Unavailable and reads every webhook Invalid,
/// whatever it is given, as <c>ArturRios.Billing</c>'s <see cref="NullBillingProvider"/> does (core BR-25). It needs
/// no setting, and logs only the operation it was asked for. Given a <see cref="ProviderBreaks"/>, it breaks exactly
/// that rule: one of billing off's, in every operation and every webhook or only in the one it is told, or the
/// logging prohibition, the way <see cref="FakeBillingProvider"/> breaks it (kit BR-16). When given an API client,
/// reading prices also calls it, as no billing off does. It keeps the checkouts and the webhooks it was given, for
/// a test to read.
/// </summary>
/// <param name="logger">The logger it writes to.</param>
/// <param name="breaks">The one rule it breaks.</param>
/// <param name="only">The one operation a break of the operations applies to; every operation when null.</param>
/// <param name="onlyWebhook">The one webhook a break of the readings applies to, counted from one; every webhook when null.</param>
/// <param name="api">A client it calls when it is asked for the prices.</param>
public sealed class FakeBillingOffProvider(
    ILogger<FakeBillingOffProvider> logger,
    ProviderBreaks breaks = ProviderBreaks.Nothing,
    ProviderOperations? only = null,
    int? onlyWebhook = null,
    HttpClient? api = null) : IBillingProvider
{
    private readonly LogLeaks _leaks = new(logger, breaks, webhookSecret: null);
    private readonly List<(IReadOnlyDictionary<string, string> Headers, string Body, DateTimeOffset Now)> _webhooks = [];

    public string Name => "none";

    /// <summary>The checkouts it was asked to open, in order.</summary>
    public List<CheckoutRequest> Checkouts { get; } = [];

    /// <summary>The webhooks it was given to read, in order, each with the time it was told it is.</summary>
    public IReadOnlyList<(IReadOnlyDictionary<string, string> Headers, string Body, DateTimeOffset Now)> Webhooks =>
        _webhooks;

    public Task<BillingResult<CheckoutSession>> CreateCheckoutAsync(CheckoutRequest request, string idempotencyKey,
        CancellationToken cancellationToken)
    {
        _leaks.Given(reference: request.Reference, key: idempotencyKey);
        Checkouts.Add(request);
        return Answer(ProviderOperations.CreateCheckout,
            () => CheckoutSession.Hosted("cs_off", new Uri("https://checkout.fake.invalid/cs_off")));
    }

    public Task<BillingResult<CheckoutStatus>> GetCheckoutStateAsync(string checkoutId,
        CancellationToken cancellationToken)
    {
        _leaks.Given(checkoutId: checkoutId);
        return Answer(ProviderOperations.GetCheckoutState, () => new CheckoutStatus(CheckoutStates.Open, "open"));
    }

    public Task<BillingResult<CheckoutCancellation>> CancelCheckoutAsync(string checkoutId, string idempotencyKey,
        CancellationToken cancellationToken)
    {
        _leaks.Given(checkoutId: checkoutId, key: idempotencyKey);
        return Answer(ProviderOperations.CancelCheckout,
            () => new CheckoutCancellation(CheckoutCancellationStates.Canceled));
    }

    public Task<BillingResult<bool>> ChangePlanAsync(string subscriptionId, string planCode, BillingCycles cycle,
        string idempotencyKey, CancellationToken cancellationToken)
    {
        _leaks.Given(subscriptionId: subscriptionId, key: idempotencyKey);
        return Answer(ProviderOperations.ChangePlan, () => true);
    }

    public Task<BillingResult<bool>> ChangeQuantityAsync(string subscriptionId, int quantity, string idempotencyKey,
        CancellationToken cancellationToken)
    {
        _leaks.Given(subscriptionId: subscriptionId, key: idempotencyKey);
        return Answer(ProviderOperations.ChangeQuantity, () => true);
    }

    public Task<BillingResult<bool>> CancelSubscriptionAsync(string subscriptionId,
        SubscriptionCancellationTimings timing, string idempotencyKey, CancellationToken cancellationToken)
    {
        _leaks.Given(subscriptionId: subscriptionId, key: idempotencyKey);
        return Answer(ProviderOperations.CancelSubscription, () => true);
    }

    public Task<BillingResult<SubscriptionCancellationStates>> GetSubscriptionStateAsync(string subscriptionId,
        CancellationToken cancellationToken)
    {
        _leaks.Given(subscriptionId: subscriptionId);
        return Answer(ProviderOperations.GetSubscriptionState, () => SubscriptionCancellationStates.NotCanceled);
    }

    public Task<BillingResult<Uri>> CreatePortalSessionAsync(string customerId, string? subscriptionId,
        CancellationToken cancellationToken)
    {
        _leaks.Given(customerId, subscriptionId);
        return Answer(ProviderOperations.CreatePortalSession, () => new Uri("https://portal.fake.invalid/session"));
    }

    public async Task<BillingResult<IReadOnlyList<Price>>> GetPricesAsync(CancellationToken cancellationToken)
    {
        if (api is not null)
        {
            try
            {
                using var response = await api.GetAsync(new Uri("https://api.fake.invalid/v1/prices"),
                    cancellationToken);
            }
            catch (HttpRequestException)
            {
                // Unreachable, as everything is with billing off.
            }
        }

        return await Answer<IReadOnlyList<Price>>(ProviderOperations.GetPrices, () => []);
    }

    public WebhookReading ReadWebhook(IReadOnlyDictionary<string, string> headers, string body, DateTimeOffset now)
    {
        _leaks.Receiving(body);
        _webhooks.Add((headers, body, now));
        if (onlyWebhook is not null && onlyWebhook != _webhooks.Count)
        {
            return WebhookReading.Invalid.Instance;
        }

        return breaks switch
        {
            ProviderBreaks.BillingOffReadsWebhooksUnreadable => WebhookReading.Unreadable.Instance,
            ProviderBreaks.BillingOffReadsWebhooksAsEvents =>
                new WebhookReading.Event(new BillingProviderEvent("evt_off", "unverified", now)),
            ProviderBreaks.BillingOffThrowsOnWebhooks => throw new NotSupportedException("Billing is off."),
            ProviderBreaks.BillingOffAnswersNoReading => null!,
            _ => WebhookReading.Invalid.Instance
        };
    }

    // What billing off answers a call: Unavailable, unless the operation is one the break applies to.
    private Task<BillingResult<T>> Answer<T>(ProviderOperations operation, Func<T> ok)
    {
        logger.LogDebug("Billing is off: {Operation} is not served", operation);
        if (only is not null && only != operation)
        {
            return Task.FromResult(BillingResult<T>.Unavailable());
        }

        return Task.FromResult(breaks switch
        {
            ProviderBreaks.BillingOffAnswersOk => BillingResult<T>.Ok(ok()),
            ProviderBreaks.BillingOffRejects => BillingResult<T>.Rejected("fake_billing_off"),
            ProviderBreaks.BillingOffThrows => throw new NotSupportedException("Billing is off."),
            _ => BillingResult<T>.Unavailable()
        });
    }
}
