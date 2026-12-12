namespace ArturRios.Billing.Testing;

/// <summary>
/// A provider's capability declaration: what it states about the things the contract lets providers differ on. The kit
/// checks the provider against it, and never infers a capability from the stub's answers.
/// </summary>
public sealed record ProviderCapabilities
{
    /// <summary>The checkout styles the provider supports; at least one.</summary>
    public required IReadOnlySet<CheckoutStyles> Styles { get; init; }

    /// <summary>Whether an open checkout can be canceled at the provider.</summary>
    public required bool CanCancelCheckout { get; init; }

    /// <summary>Every subscription status the provider documents, each listed once, with its neutral state.</summary>
    /// <remarks><see cref="SubscriptionStates.Unknown"/> is what an undocumented status maps to, never a declared state.</remarks>
    public required IReadOnlyList<DocumentedStatus<SubscriptionStates>> SubscriptionStatuses { get; init; }

    /// <summary>Every checkout status the provider documents, each listed once, with its neutral state.</summary>
    public required IReadOnlyList<DocumentedStatus<CheckoutStates>> CheckoutStatuses { get; init; }

    /// <summary>How far a webhook's timestamp may be from <c>now</c>, either way; greater than zero.</summary>
    public required TimeSpan WebhookTolerance { get; init; }

    /// <summary>The currencies the provider's prices are sold in, as ISO 4217 codes.</summary>
    public required IReadOnlyList<string> Currencies { get; init; }

    /// <summary>Whether the provider's API takes idempotency keys, so the package must pass each one unchanged.</summary>
    public required bool TakesIdempotencyKeys { get; init; }

    /// <summary>
    /// Lists the declaration's faults: no checkout style, a status listed twice, a subscription status declared as
    /// <see cref="SubscriptionStates.Unknown"/>, or a webhook tolerance that is not greater than zero.
    /// </summary>
    /// <returns>Each fault, worded to follow "the capability declaration"; empty when the declaration is valid.</returns>
    public IReadOnlyList<string> Validate()
    {
        var faults = new List<string>();
        if (Styles is null || Styles.Count == 0)
        {
            faults.Add("declares no checkout style");
        }

        faults.AddRange(Twice(SubscriptionStatuses, "subscription"));
        faults.AddRange(Twice(CheckoutStatuses, "checkout"));
        faults.AddRange((SubscriptionStatuses ?? [])
            .Where(status => status.State == SubscriptionStates.Unknown)
            .Select(status => $"declares the subscription status '{status.RawStatus}' as Unknown, which is what " +
                              "an undocumented status maps to"));

        if (WebhookTolerance <= TimeSpan.Zero)
        {
            faults.Add($"declares a webhook tolerance of {WebhookTolerance}, which is not greater than zero");
        }

        return faults;
    }

    private static IEnumerable<string> Twice<TState>(IReadOnlyList<DocumentedStatus<TState>>? statuses, string kind)
        where TState : struct, Enum =>
        (statuses ?? [])
            .GroupBy(status => status.RawStatus, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => $"lists the {kind} status '{group.Key}' twice");
}
