using ArturRios.Billing.Gateway;

namespace ArturRios.Billing.Testing;

/// <summary>One notification kind a company sends, with the neutral event type the gateway package maps it to.</summary>
/// <param name="Kind">The kind as the company writes it; compared exactly.</param>
/// <param name="Type">The neutral event type it maps to.</param>
public sealed record DocumentedNotificationKind(string Kind, GatewayEventTypes Type);
