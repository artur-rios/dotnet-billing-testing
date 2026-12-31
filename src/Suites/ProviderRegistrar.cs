namespace ArturRios.Billing.Testing;

/// <summary>
/// Registers the provider under test once more inside a check, the way the check's own registration was made: through
/// a fresh fixture, from that fixture's settings under the check's kit prefix, with the check's reference proof
/// options, into services that carry the check's log capture, clock and stubs-only guard. Only the settings differ:
/// the check says what the provider is offered of them.
/// </summary>
/// <remarks>
/// A registration made here is held to what the check's own is: a request it sends around the stub fails the check
/// (the kit's BR-20), and so does a line it logs that carries a key or a secret of the new fixture's, or a sentinel
/// the check made, once the check's body has passed (the kit's BR-16). The failure of the logging rule names the
/// registration as the operation the line was written during.
/// </remarks>
/// <param name="check">The check the registrations are made in.</param>
/// <param name="lifecycle">The check's lifecycle, which gives every registration its services.</param>
/// <param name="newFixture">Creates the fixture of one registration.</param>
internal sealed class ProviderRegistrar(CheckContext check, CheckLifecycle lifecycle,
    Func<IBillingProviderFixture> newFixture)
{
    /// <summary>
    /// Has a check's audit look for what a fixture holds that no log line may carry: its webhook secret, and the
    /// value of each of its settings whose name says it holds a key, a secret, a token or a password.
    /// </summary>
    public static void Watch(LogAudit audit, IBillingProviderFixture fixture,
        IReadOnlyDictionary<string, string> settings)
    {
        audit.Watch("the fixture's webhook secret", fixture.WebhookSecret);
        foreach (var setting in settings.Where(setting => LogAudit.NamesASecret(setting.Key))
                     .OrderBy(setting => setting.Key, StringComparer.Ordinal))
        {
            audit.Watch($"the value of the setting {setting.Key}", setting.Value);
        }
    }

    /// <summary>
    /// Registers the provider through a fresh fixture, builds its services and resolves it, from what
    /// <paramref name="offered"/> makes of the fixture's settings.
    /// </summary>
    /// <param name="circumstance">
    /// What the registration is made from, worded to follow "the failure of" and "during": "registration without the
    /// setting X".
    /// </param>
    /// <param name="offered">Given the fixture's settings, by full name, the settings the provider can read.</param>
    /// <returns>The attempt, with the failure of the registration when it failed. Nothing is thrown for it.</returns>
    public async Task<RegistrationAttempt> RegisterAsync(string circumstance,
        Func<IReadOnlyDictionary<string, string>, IReadOnlyDictionary<string, string>> offered)
    {
        var fixture = newFixture();
        var settings = CheckLifecycle.Copy(fixture.Settings(check.Prefix, ConformanceCatalog.Default));
        Watch(check.Audit, fixture, settings);
        var given = CheckLifecycle.Copy(offered(settings));

        using var registering = check.Audit.During(circumstance);
        var failure = await lifecycle.TryRegisterAsync<IBillingProvider>(services => fixture.Register(services,
            name => given.GetValueOrDefault(name), check.Prefix, check.ProofOptions));
        return new RegistrationAttempt(circumstance, settings, given, failure);
    }
}
