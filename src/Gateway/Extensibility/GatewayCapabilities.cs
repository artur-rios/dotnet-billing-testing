using ArturRios.Billing.Gateway;

namespace ArturRios.Billing.Testing;

/// <summary>
/// A gateway package's capability declaration. The kit checks the gateway against it, and never infers a capability
/// from the stub's answers.
/// </summary>
public sealed record GatewayCapabilities
{
    /// <summary>The company's name, as the gateway and its factory report it.</summary>
    public required string Company { get; init; }

    /// <summary>The currencies the gateway charges in, as ISO 4217 codes; at least one.</summary>
    public required IReadOnlySet<string> Currencies { get; init; }

    /// <summary>The method interfaces the gateway implements; at least one.</summary>
    public required IReadOnlySet<GatewayMethodInterfaces> MethodInterfaces { get; init; }

    /// <summary>Whether the package passes each request's idempotency key to the company.</summary>
    public required bool PassesIdempotencyKeys { get; init; }

    /// <summary>How far a notification's signing time may be from <c>now</c>, either way; greater than zero.</summary>
    public required TimeSpan NotificationTolerance { get; init; }

    /// <summary>The company's notification kinds the package maps, each listed once, with its neutral type.</summary>
    public required IReadOnlyList<DocumentedNotificationKind> NotificationKinds { get; init; }

    /// <summary>One notification kind the company sends and the package does not map, which must read Ignored.</summary>
    public required string UnmappedKind { get; init; }

    /// <summary>
    /// Whether the package verifies a notification by reading its object back from the company, so reading one may
    /// call the stub; false unless set.
    /// </summary>
    public bool VerifiesByReadingBack { get; init; }

    /// <summary>
    /// Whether the package prepares a card entry without calling the company, so the company's answers cannot reach
    /// <see cref="ICardGateway.PrepareCardEntryAsync(CardEntryRequest, CancellationToken)"/>: the kit then checks it answers Succeeded with no call to the stub,
    /// rather than passing on the stub's declines and failures; false unless set.
    /// </summary>
    public bool PreparesCardEntryLocally { get; init; }

    /// <summary>
    /// Lists the declaration's faults: no currency, no method interface, a notification kind listed twice, or a
    /// notification tolerance that is not greater than zero.
    /// </summary>
    /// <returns>Each fault, worded to follow "the capability declaration"; empty when the declaration is valid.</returns>
    public IReadOnlyList<string> Validate()
    {
        var faults = new List<string>();
        if (Currencies is null || Currencies.Count == 0)
        {
            faults.Add("declares no currency");
        }

        if (MethodInterfaces is null || MethodInterfaces.Count == 0)
        {
            faults.Add("declares no method interface");
        }

        faults.AddRange((NotificationKinds ?? [])
            .GroupBy(kind => kind.Kind, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => $"lists the notification kind '{group.Key}' twice"));

        if (NotificationTolerance <= TimeSpan.Zero)
        {
            faults.Add($"declares a notification tolerance of {NotificationTolerance}, which is not greater than zero");
        }

        return faults;
    }
}
