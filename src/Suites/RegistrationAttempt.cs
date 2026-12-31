namespace ArturRios.Billing.Testing;

/// <summary>
/// One registration a check made besides its own, and how it ended: what it was offered, and the failure of
/// registering the provider, building its services or resolving it, if there was one.
/// </summary>
/// <param name="Circumstance">What the registration was made from, worded to follow "the failure of".</param>
/// <param name="Settings">The settings the registration's fixture gave, complete, by full name.</param>
/// <param name="Offered">The settings the provider was offered: the fixture's, as the check changed them.</param>
/// <param name="Failure">What registering threw; null when the provider was registered and resolved.</param>
internal sealed record RegistrationAttempt(string Circumstance, IReadOnlyDictionary<string, string> Settings,
    IReadOnlyDictionary<string, string> Offered, Exception? Failure);
