namespace ArturRios.Billing.Testing;

/// <summary>One status a provider documents, with the neutral state it maps to.</summary>
/// <param name="RawStatus">The status as the provider writes it; compared exactly.</param>
/// <param name="State">The neutral state the status maps to.</param>
/// <typeparam name="TState">The neutral state enum: <see cref="SubscriptionStates"/> or <see cref="CheckoutStates"/>.</typeparam>
public sealed record DocumentedStatus<TState>(string RawStatus, TState State) where TState : struct, Enum;
