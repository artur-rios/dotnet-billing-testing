using Microsoft.Extensions.Logging;

namespace ArturRios.Billing.Testing.Tests.Fakes;

/// <summary>
/// What a <see cref="FakeBillingProvider"/> that breaks the logging prohibition (kit BR-16) writes about what it is
/// given, each <see cref="ProviderBreaks"/> in one place of a line: its message, a structured value, a scope or an
/// exception. The conforming provider writes none of it.
/// </summary>
/// <param name="logger">The provider's logger.</param>
/// <param name="breaks">The one rule the provider breaks.</param>
/// <param name="webhookSecret">The secret the provider verifies its webhooks under, if it has one.</param>
internal sealed class LogLeaks(ILogger logger, ProviderBreaks breaks, string? webhookSecret)
{
    /// <summary>
    /// Where the running test is told each time a fake provider wrote a line carrying a value the contract forbids:
    /// the test sets a list, and reads from it whether the check it ran had anything leaked into its logs.
    /// </summary>
    public static readonly AsyncLocal<List<string>?> Witness = new();

    /// <summary>Tells the running test, when it listens, that a line carrying a forbidden value was written.</summary>
    public static void Wrote(string what) => Witness.Value?.Add(what);

    /// <summary>What the provider writes when a call gives it ids, a reference or a key.</summary>
    public void Given(string? customerId = null, string? subscriptionId = null, string? checkoutId = null,
        string? reference = null, string? key = null)
    {
        switch (breaks)
        {
            case ProviderBreaks.LogsCustomerIds when Told(customerId):
                logger.LogInformation("Opening the portal of {CustomerId}", customerId);
                break;
            case ProviderBreaks.LogsSubscriptionIds when Told(subscriptionId):
                logger.LogInformation("Working on the subscription {SubscriptionId}", subscriptionId);
                break;
            case ProviderBreaks.LogsCheckoutIds when Told(checkoutId):
                logger.LogInformation("Working on the checkout {CheckoutId}", checkoutId);
                break;
            case ProviderBreaks.LogsReferences when Told(reference):
                logger.LogInformation("Opening a checkout for {Reference}", reference);
                break;
            case ProviderBreaks.LogsIdempotencyKeys when Told(key):
                logger.LogDebug("Sending the idempotency key {IdempotencyKey}", key);
                break;
            case ProviderBreaks.LogsRealUrls when Told(subscriptionId):
                logger.LogInformation("Calling {Method} {Url}", "POST",
                    new Uri($"https://api.fake.invalid/v1/subscriptions/{subscriptionId}"));
                break;
            case ProviderBreaks.LogsCustomerIdsAsStructuredValues when Told(customerId):
                logger.Log(LogLevel.Information, default,
                    new KeyValuePair<string, object?>[] { new("CustomerId", customerId) }, null,
                    (_, _) => "Opening the portal");
                break;
            case ProviderBreaks.LogsIdempotencyKeysAsAListedValue when Told(key):
                logger.Log(LogLevel.Debug, default,
                    new KeyValuePair<string, object?>[] { new("IdempotencyKeys", new List<string> { key! }) }, null,
                    (_, _) => "Sending a call");
                break;
            case ProviderBreaks.LogsSubscriptionIdsInScopes when Told(subscriptionId):
                using (logger.BeginScope(new Dictionary<string, object> { ["SubscriptionId"] = subscriptionId! }))
                {
                    logger.LogInformation("Working on a subscription");
                }

                break;
            case ProviderBreaks.LogsCheckoutIdsInMessageScopes when Told(checkoutId):
                using (logger.BeginScope("Checkout {CheckoutId}", checkoutId))
                {
                    logger.LogInformation("Working on a checkout");
                }

                break;
            case ProviderBreaks.LogsReferencesInExceptions when Told(reference):
                logger.LogError(new InvalidOperationException($"No checkout could be opened for {reference}."),
                    "Opening a checkout failed");
                break;
            case ProviderBreaks.LogsIdempotencyKeysInInnerExceptions when Told(key):
                logger.LogError(new InvalidOperationException("The call failed.",
                    new ArgumentException($"The key {key} was used before.")), "A call failed");
                break;
            case ProviderBreaks.LogsEveryIdReferenceAndKey
                when new[] { customerId, subscriptionId, checkoutId, reference, key }.Where(Told).ToList() is
                { Count: > 0 } given:
                given.ForEach(value => logger.LogInformation("Given {Value}", value));
                break;
            default:
                return;
        }

        Wrote(breaks.ToString());
    }

    /// <summary>What the provider writes about the customer of a checkout it opens.</summary>
    public void Opening(CheckoutRequest request)
    {
        if (breaks == ProviderBreaks.LogsCustomerEmails && Told(request.CustomerEmail))
        {
            logger.LogInformation("Opening a checkout for {CustomerEmail}", request.CustomerEmail);
            Wrote("an email");
        }
    }

    /// <summary>What the provider writes when it is given a webhook, before it reads it.</summary>
    public void Receiving(string body)
    {
        switch (breaks)
        {
            case ProviderBreaks.LogsItsWebhookSecret when Told(webhookSecret):
                logger.LogDebug("Verifying a webhook under {Secret}", webhookSecret);
                Wrote(breaks.ToString());
                break;
            case ProviderBreaks.LogsWebhookBodies:
                Body("Received the webhook {Body}", body);
                break;
        }
    }

    /// <summary>What the provider writes when a webhook is authentic and no event it can read.</summary>
    public void Unreadable(string body)
    {
        switch (breaks)
        {
            case ProviderBreaks.LogsUnreadableBodies:
            case ProviderBreaks.LogsShortUnreadableBodies when body.Length < LogAudit.ShortestValue:
                Body("Could not read the webhook {Body}", body);
                break;
        }
    }

    /// <summary>What the provider writes when it has read an event.</summary>
    public void Read(BillingProviderEvent read)
    {
        switch (breaks)
        {
            case ProviderBreaks.LogsTheSubscriptionsOfEvents when read.Subscription is { } subscription:
                logger.LogInformation("Read an event about the subscription {SubscriptionId}", subscription.Id);
                Wrote(breaks.ToString());
                break;
            case ProviderBreaks.LogsTheReferencesOfEvents
                when (read.Subscription?.Reference ?? read.Purchase?.Reference) is { } reference:
                logger.LogInformation("Read an event of the checkout for {Reference}", reference);
                Wrote(breaks.ToString());
                break;
            case ProviderBreaks.LogsWhatIsNotForbidden:
                logger.LogInformation("Read the event {EventId} of type {Type}, a {Status} subscription to {PlanCode}",
                    read.EventId, read.EventType, read.Subscription?.RawStatus, read.Subscription?.PlanCode);
                break;
        }
    }

    /// <summary>What the provider writes about a call's answer, which the contract lets it.</summary>
    public void Answered(ProviderOperations operation, StubAnswer answer)
    {
        if (breaks == ProviderBreaks.LogsWhatIsNotForbidden)
        {
            logger.LogWarning("{Operation} was answered {Kind} with the code {Code} and the status {Status}",
                operation, answer.Kind, answer.ErrorCode ?? "null", answer.RawStatus ?? "{}");
        }
    }

    // A body is a leak the kit looks for from the shortest one it looks for up.
    private void Body(string template, string body)
    {
        logger.LogDebug(template, body);
        if (body.Length >= LogAudit.ShortestValue)
        {
            Wrote(breaks.ToString());
        }
    }

    private static bool Told(string? value) => !string.IsNullOrEmpty(value);
}
