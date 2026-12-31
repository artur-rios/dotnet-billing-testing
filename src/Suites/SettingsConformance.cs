using Xunit;

namespace ArturRios.Billing.Testing;

/// <summary>
/// The settings suite for a provider package: the package reads its settings under the prefix it is given and
/// nowhere else; registration fails, naming the setting in full, when a required setting is missing; no registration
/// failure shows the value of a setting; registering the provider calls nothing; and the provider's name is a
/// lowercase identifier a URL path segment can hold (core BR-23, BR-24 and BR-26).
/// </summary>
/// <typeparam name="TFixture">The provider's fixture, created afresh for every check and each registration.</typeparam>
/// <remarks>
/// <para>
/// Derive it once per fixture in the provider's test project; xUnit runs every check. Every check begins as the
/// checks of the other suites do, with the provider registered through a fresh fixture from that fixture's
/// <see cref="IBillingProviderFixture.Settings"/> under a fresh kit prefix, its services built and the provider
/// resolved: a fixture whose own settings do not register fails each check under the kit's FR-PL-02, as everywhere.
/// </para>
/// <para>
/// Three checks then register the provider again themselves, each time through one more fresh fixture, from that
/// fixture's settings under the same prefix with one thing changed: every setting offered under its name without the
/// prefix, and none under it; one setting left out; or one setting given a value of the kit's own. A registration is
/// the fixture's <see cref="IBillingProviderFixture.Register"/>, the building of the services and the resolving of
/// the <see cref="IBillingProvider"/>: it fails when any of the three throws, whatever the exception, so a package
/// may check its settings when it is registered or when its provider is built. The failure's message is the
/// exception's, with its inner exceptions'.
/// </para>
/// <para>
/// The kit cannot tell a setting a package requires from one it does without, so the fixture names the required
/// ones in <see cref="IBillingProviderFixture.RequiredSettings"/>. A setting it does not name is never expected to
/// fail a registration.
/// </para>
/// <para>
/// A value a failure must not show is the value of any setting of the registration's fixture, and the value the kit
/// gave one, of eight characters or more, written as it is anywhere in the message: a shorter one (a region, a
/// flag) is not looked for, since a message would carry it by chance. A failure of this suite never quotes one:
/// where it repeats a provider's message, each value in it is replaced by the name of its setting.
/// </para>
/// <para>
/// What the provider logs during each of these registrations is held to the logging prohibition with the rest of
/// the check (the kit's BR-16): the keys and secrets of every fixture's settings, and the value the kit gives a
/// setting whose name says it holds a key, a secret, a token or a password, are looked for in every line.
/// </para>
/// </remarks>
public abstract class SettingsConformance<TFixture> : ConformanceSuite<TFixture>
    where TFixture : IBillingProviderFixture, new()
{
    private const string WithoutThePrefix =
        "registration from the fixture's settings offered without the kit prefix, and none under it";

    private const string NameExpected =
        "the provider's Name to be a non-empty lowercase identifier usable as a URL path segment (lowercase " +
        "letters, digits, '-', '.', '_' and '~')";

    /// <summary>
    /// FR-ST-01: the provider registers from settings under the kit prefix, asking for every setting by a name that
    /// begins with the prefix and an underscore, and does not register from the same settings offered under their
    /// names without the prefix (core BR-23).
    /// </summary>
    /// <remarks>
    /// The names are the ones the provider asked the kit's read function for while it was registered and resolved.
    /// A fixture that gives a setting outside the prefix fails the check under the kit's FR-PL-02.
    /// </remarks>
    [Fact]
    public Task SettingsAreReadUnderTheKitPrefix() => CheckRegistrationsAsync(async (check, registrar) =>
    {
        var under = $"{check.Prefix}_";
        if (check.Settings.Keys.Order(StringComparer.Ordinal).FirstOrDefault(name => !Under(name)) is { } outside)
        {
            Fail(KitRules.Registration, $"every setting the fixture gives to be under the kit prefix {check.Prefix}",
                $"the setting {outside} is not");
        }

        if (check.SettingsRead.FirstOrDefault(name => !Under(name)) is { } read)
        {
            Fail(ProviderRules.SettingsPrefix,
                $"registration to read every setting under the kit prefix {check.Prefix}", $"it read {read}");
        }

        var registration = await registrar.RegisterAsync(WithoutThePrefix,
            settings => Unprefixed(settings, check.Prefix));
        if (registration.Failure is null)
        {
            Fail(ProviderRules.SettingsPrefix, $"{WithoutThePrefix}, to fail", "it succeeded");
        }

        bool Under(string name) => name.StartsWith(under, StringComparison.Ordinal);
    });

    /// <summary>
    /// FR-ST-02: registration fails, with a message that names the setting in full, prefix included, when any one
    /// of the settings the fixture names as required is left out, each in turn (core BR-24).
    /// </summary>
    /// <remarks>
    /// A fixture whose <see cref="IBillingProviderFixture.RequiredSettings"/> names no setting, or one its
    /// <see cref="IBillingProviderFixture.Settings"/> do not hold, fails the check under the kit's FR-PL-02.
    /// </remarks>
    [Fact]
    public Task AMissingRequiredSettingFailsRegistrationNamingIt() => CheckRegistrationsAsync(async (check, registrar) =>
    {
        foreach (var name in Required(check))
        {
            var registration = await registrar.RegisterAsync(Without(name), settings => Except(settings, name));
            if (registration.Failure is not { } failure)
            {
                Fail(ProviderRules.Setting, $"{Without(name)} to fail naming it", "it succeeded");
            }
            else if (!Messages(failure).Contains(name, StringComparison.Ordinal))
            {
                Fail(ProviderRules.Setting, $"{Without(name)} to fail naming it",
                    $"it failed without naming it, with {failure.GetType().Name}: {Redacted(registration, failure)}");
            }
        }
    });

    /// <summary>
    /// FR-ST-03: no registration failure shows the value of a setting, for each registration of the suite that
    /// fails: the one from settings offered without the kit prefix; one with each setting of the fixture left out,
    /// required or not; and one with each setting given a value of the kit's own in place of the fixture's, which a
    /// package that checks the setting's form refuses (core BR-24).
    /// </summary>
    /// <remarks>
    /// A registration that succeeds has no failure to read: whether it should have failed is another check's to
    /// say. The value the kit gives a setting is made for the check, and is a sentinel secret where the setting's
    /// name says it holds a key, a secret, a token or a password, so a line that logs it fails the check too.
    /// </remarks>
    [Fact]
    public Task NoRegistrationFailureShowsASettingsValue() => CheckRegistrationsAsync(async (check, registrar) =>
    {
        var names = check.Settings.Keys.Order(StringComparer.Ordinal).ToList();
        var registrations = new List<RegistrationAttempt>
        {
            await registrar.RegisterAsync(WithoutThePrefix, settings => Unprefixed(settings, check.Prefix))
        };
        foreach (var name in names)
        {
            registrations.Add(await registrar.RegisterAsync(Without(name), settings => Except(settings, name)));
        }

        foreach (var name in names)
        {
            var value = check.Sentinels.Next(LogAudit.NamesASecret(name) ? "secret" : "setting");
            registrations.Add(await registrar.RegisterAsync(
                $"registration with a value of the kit's own for the setting {name}",
                settings => new Dictionary<string, string>(settings) { [name] = value }));
        }

        foreach (var registration in registrations)
        {
            if (registration.Failure is { } failure && Shown(registration, Messages(failure)) is { } shown)
            {
                Fail(ProviderRules.Setting, $"the failure of {registration.Circumstance} to show no setting's value",
                    $"it shows {shown}");
            }
        }
    });

    /// <summary>
    /// FR-ST-04: registering the provider from the fixture's settings, building its services and resolving it makes
    /// no call to the stub (the kit's FR-ST-04).
    /// </summary>
    [Fact]
    public Task RegistrationMakesNoStubCall() => CheckAsync(check =>
    {
        var calls = check.Stub.Calls;
        if (calls.Count > 0)
        {
            Fail(KitRules.NoCallAtRegistration, "registering the provider to make no call to the stub",
                $"the stub received {string.Join(", ", calls.Select(call => call.Operation))}");
        }

        return Task.CompletedTask;
    });

    /// <summary>
    /// FR-ST-05: the provider's <see cref="IBillingProvider.Name"/> is a non-empty lowercase identifier usable as a
    /// URL path segment, such as a webhook route's <c>{provider}</c> (core BR-26).
    /// </summary>
    /// <remarks>
    /// It is made only of what a path segment takes without escaping, in lower case: the letters <c>a</c> to
    /// <c>z</c>, digits, <c>-</c>, <c>.</c>, <c>_</c> and <c>~</c>. And it is neither <c>.</c> nor <c>..</c>, the
    /// two segments a URL resolves away.
    /// </remarks>
    [Fact]
    public Task TheProvidersNameIsALowercasePathSegment() => CheckAsync(check =>
    {
        var name = check.Provider.Name;
        var fault = name switch
        {
            null => "it is null",
            "" => "it is empty",
            "." or ".." => $"it is '{name}', a dot segment, which a URL resolves away",
            _ when !name.All(IsUnreservedInLowerCase) => $"it is '{name}'",
            _ => null
        };
        if (fault is not null)
        {
            Fail(ProviderRules.Name, NameExpected, fault);
        }

        return Task.CompletedTask;
    });

    private static bool IsUnreservedInLowerCase(char character) =>
        character is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-' or '.' or '_' or '~';

    private static string Without(string name) => $"registration without the setting {name}";

    private static IReadOnlyDictionary<string, string> Except(IReadOnlyDictionary<string, string> settings,
        string name) => settings.Where(setting => setting.Key != name).ToDictionary();

    // Every setting under its name without the kit prefix, and none under the prefix: what a package that read its
    // settings by their bare names would find.
    private static Dictionary<string, string> Unprefixed(IReadOnlyDictionary<string, string> settings, string prefix)
    {
        var under = $"{prefix}_";
        var unprefixed = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, value) in settings)
        {
            unprefixed[name.StartsWith(under, StringComparison.Ordinal) ? name[under.Length..] : name] = value;
        }

        return unprefixed;
    }

    // The settings the fixture names as required, in a fixed order: at least one, each a setting the fixture gives.
    private static List<string> Required(CheckContext check)
    {
        var named = check.Fixture.RequiredSettings(check.Prefix) ?? [];
        if (named.Count == 0)
        {
            Fail(KitRules.Registration, "the fixture's RequiredSettings to name at least one setting",
                "it names none");
        }

        var required = named.Distinct().Order(StringComparer.Ordinal).ToList();
        if (required.FirstOrDefault(name => !check.Settings.ContainsKey(name)) is { } unknown)
        {
            Fail(KitRules.Registration, "every setting the fixture's RequiredSettings names to be one of its Settings",
                $"{unknown} is not");
        }

        return required;
    }

    // A failure's message, with its inner exceptions'.
    private static string Messages(Exception failure)
    {
        var messages = new List<string>();
        for (var current = failure; current is not null; current = current.InnerException)
        {
            messages.Add(current.Message);
        }

        return string.Join(" ", messages);
    }

    // The values a failure of a registration must not show, each with the name of its setting: the value the kit gave
    // a setting, then the fixture's own. One shorter than the shortest value looked for is left out.
    private static IEnumerable<(string What, string Value)> Values(RegistrationAttempt registration)
    {
        var fixtures = registration.Settings.Values.ToHashSet(StringComparer.Ordinal);
        return registration.Offered.Where(setting => !fixtures.Contains(setting.Value))
            .OrderBy(setting => setting.Key, StringComparer.Ordinal)
            .Select(setting => ($"the value the kit gave the setting {setting.Key}", setting.Value))
            .Concat(registration.Settings.OrderBy(setting => setting.Key, StringComparer.Ordinal)
                .Select(setting => ($"the value of the setting {setting.Key}", setting.Value)))
            .Where(setting => setting.Value.Length >= LogAudit.ShortestValue);
    }

    // What a failure's message shows that it must not, named and never quoted; null when it shows nothing.
    private static string? Shown(RegistrationAttempt registration, string message) => Values(registration)
        .Where(setting => message.Contains(setting.Value, StringComparison.Ordinal))
        .Select(setting => setting.What).FirstOrDefault();

    // A failure's message as a failure of this suite repeats it: each value it shows replaced by the name of its
    // setting, the longest first.
    private static string Redacted(RegistrationAttempt registration, Exception failure) => Values(registration)
        .OrderByDescending(setting => setting.Value.Length)
        .Aggregate(Messages(failure), (text, setting) =>
            text.Replace(setting.Value, $"<{setting.What}>", StringComparison.Ordinal));
}
