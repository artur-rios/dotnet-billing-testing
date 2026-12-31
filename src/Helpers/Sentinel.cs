namespace ArturRios.Billing.Testing;

/// <summary>One sentinel value <see cref="Sentinels"/> made.</summary>
/// <param name="Kind">What the value stands for.</param>
/// <param name="Value">The value: found in a log line, it leaked.</param>
public sealed record Sentinel(SentinelKinds Kind, string Value);
