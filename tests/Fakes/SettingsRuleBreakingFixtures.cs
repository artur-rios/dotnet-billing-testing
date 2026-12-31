using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ArturRios.Billing.Testing.Tests.Fakes;

/// <summary>
/// Its package reads a setting it does not find under the prefix it is given by its bare name, as a package that
/// reads the environment itself would (core BR-23).
/// </summary>
public sealed class FallsBackToSettingsWithoutThePrefixFixture : FakeFixture
{
    protected override FakeSettings ReadSettings(Func<string, string?> read, string prefix) =>
        base.ReadSettings(name => read(name) ?? read(name[(prefix.Length + 1)..]), prefix);
}

/// <summary>Its package reads one setting of its own, a region, by a name the prefix is not part of (core BR-23).</summary>
public sealed class ReadsASettingWithoutThePrefixFixture : FakeFixture
{
    protected override FakeSettings ReadSettings(Func<string, string?> read, string prefix)
    {
        _ = read("FAKE_REGION");
        return base.ReadSettings(read, prefix);
    }
}

/// <summary>Gives a setting that is not under the kit prefix, which its package never reads (kit FR-PL-02).</summary>
public sealed class GivesASettingOutsideThePrefixFixture : FakeFixture
{
    public override IReadOnlyDictionary<string, string> Settings(string prefix, ConformanceCatalog catalog) =>
        new Dictionary<string, string>(base.Settings(prefix, catalog)) { ["FAKE_REGION"] = "us-east1" };
}

/// <summary>
/// Its package starts without a webhook secret, with one of its own, though its fixture names the setting as required
/// (core BR-24).
/// </summary>
public sealed class StartsWithoutItsWebhookSecretFixture : FakeFixture
{
    protected override FakeSettings ReadSettings(Func<string, string?> read, string prefix) => base.ReadSettings(
        name => read(name) ?? (name == $"{prefix}_WEBHOOK_SECRET" ? "whsec_the_package_default" : null), prefix);
}

/// <summary>Its package refuses to start without a required setting, and does not say which (core BR-24).</summary>
public sealed class NamesNoMissingSettingFixture : FakeFixture
{
    protected override FakeSettings ReadSettings(Func<string, string?> read, string prefix)
    {
        try
        {
            return base.ReadSettings(read, prefix);
        }
        catch (InvalidOperationException failure) when (failure.Message.EndsWith("is not set."))
        {
            throw new InvalidOperationException("A required setting is not set.");
        }
    }
}

/// <summary>
/// Its package names a missing setting by its name under the prefix, not in full: <c>API_KEY</c>, where the app set
/// <c>{PREFIX}_API_KEY</c> (core BR-24).
/// </summary>
public sealed class NamesAMissingSettingWithoutItsPrefixFixture : FakeFixture
{
    protected override FakeSettings ReadSettings(Func<string, string?> read, string prefix)
    {
        try
        {
            return base.ReadSettings(read, prefix);
        }
        catch (InvalidOperationException failure) when (failure.Message.EndsWith("is not set."))
        {
            throw new InvalidOperationException(failure.Message.Replace($"{prefix}_", ""));
        }
    }
}

/// <summary>Names no required setting (kit FR-PL-02).</summary>
public sealed class NamesNoRequiredSettingFixture : FakeFixture
{
    public override IReadOnlyCollection<string> RequiredSettings(string prefix) => [];
}

/// <summary>Gives no list of required settings at all (kit FR-PL-02).</summary>
public sealed class GivesNoRequiredSettingsFixture : FakeFixture
{
    public override IReadOnlyCollection<string> RequiredSettings(string prefix) => null!;
}

/// <summary>Names as required a setting its settings do not hold (kit FR-PL-02).</summary>
public sealed class RequiresASettingItDoesNotGiveFixture : FakeFixture
{
    public override IReadOnlyCollection<string> RequiredSettings(string prefix) =>
        [.. base.RequiredSettings(prefix), $"{prefix}_REGION"];
}

/// <summary>Its package cannot start without its plan map either, and its fixture says so: no break.</summary>
public sealed class RequiresItsPlanMapFixture : FakeFixture
{
    public override IReadOnlyCollection<string> RequiredSettings(string prefix) =>
        [.. base.RequiredSettings(prefix), $"{prefix}_PLANS"];

    protected override FakeSettings ReadSettings(Func<string, string?> read, string prefix)
    {
        new PrefixedSettings(read, prefix).Required("PLANS");
        return base.ReadSettings(read, prefix);
    }
}

/// <summary>
/// Its package says, when a required setting is missing, which API key it was given: the failure shows the value of
/// another setting (core BR-24).
/// </summary>
public sealed class ShowsItsApiKeyWhenASettingIsMissingFixture : FakeFixture
{
    protected override FakeSettings ReadSettings(Func<string, string?> read, string prefix)
    {
        try
        {
            return base.ReadSettings(read, prefix);
        }
        catch (InvalidOperationException failure) when (failure.Message.EndsWith("is not set."))
        {
            throw new InvalidOperationException($"{failure.Message} The API key given is {read($"{prefix}_API_KEY")}.");
        }
    }
}

/// <summary>
/// Its package says, when a required setting is missing, which values it does have, and not which setting it lacks:
/// the failure names no setting, and shows the values of others (core BR-24).
/// </summary>
public sealed class ListsTheValuesItHasWhenASettingIsMissingFixture : FakeFixture
{
    protected override FakeSettings ReadSettings(Func<string, string?> read, string prefix)
    {
        try
        {
            return base.ReadSettings(read, prefix);
        }
        catch (InvalidOperationException failure) when (failure.Message.EndsWith("is not set."))
        {
            var given = new[] { read($"{prefix}_API_KEY"), read($"{prefix}_WEBHOOK_SECRET") }.OfType<string>();
            throw new InvalidOperationException(
                $"Cannot start with only {string.Join(" and ", given)}: a required setting is not set.");
        }
    }
}

/// <summary>
/// Its package wraps the failure of a missing setting around one of its own that carries its webhook secret: the
/// value is in an inner exception's message (core BR-24).
/// </summary>
public sealed class ShowsItsWebhookSecretInAnInnerFailureFixture : FakeFixture
{
    protected override FakeSettings ReadSettings(Func<string, string?> read, string prefix)
    {
        try
        {
            return base.ReadSettings(read, prefix);
        }
        catch (InvalidOperationException failure) when (failure.Message.EndsWith("is not set."))
        {
            throw new InvalidOperationException(failure.Message,
                new ArgumentException($"Read with the secret {read($"{prefix}_WEBHOOK_SECRET")}."));
        }
    }
}

/// <summary>Its package quotes a plan map it cannot read in the failure that refuses it (core BR-24).</summary>
public sealed class QuotesTheSettingItRefusesFixture : FakeFixture
{
    protected override FakeSettings ReadSettings(Func<string, string?> read, string prefix)
    {
        try
        {
            return base.ReadSettings(read, prefix);
        }
        catch (InvalidOperationException failure) when (failure.Message.Contains($"{prefix}_PLANS is invalid"))
        {
            throw new InvalidOperationException($"{failure.Message} It holds '{read($"{prefix}_PLANS")}'.");
        }
    }
}

/// <summary>
/// Its package has an optional setting of its own, a region, which every failure of a missing setting mentions: a
/// value of seven characters, one too short to be looked for, so no break.
/// </summary>
public class MentionsItsSevenCharacterRegionFixture : FakeFixture
{
    protected virtual string Region => "us-east";

    public override IReadOnlyDictionary<string, string> Settings(string prefix, ConformanceCatalog catalog) =>
        new Dictionary<string, string>(base.Settings(prefix, catalog)) { [$"{prefix}_REGION"] = Region };

    protected override FakeSettings ReadSettings(Func<string, string?> read, string prefix)
    {
        try
        {
            return base.ReadSettings(read, prefix);
        }
        catch (InvalidOperationException failure) when (failure.Message.EndsWith("is not set."))
        {
            throw new InvalidOperationException(
                $"{failure.Message} The region is {new PrefixedSettings(read, prefix).Optional("REGION") ?? "the default one"}.");
        }
    }
}

/// <summary>
/// The same package with a region of eight characters, the shortest value looked for: its failures show the value of
/// a setting (core BR-24).
/// </summary>
public sealed class ShowsItsEightCharacterRegionFixture : MentionsItsSevenCharacterRegionFixture
{
    protected override string Region => "us-east1";
}

/// <summary>Its package asks its API for the prices while it is registered (kit FR-ST-04).</summary>
public sealed class CallsItsApiWhenRegisteredFixture : FakeFixture
{
    public override void Register(IServiceCollection services, Func<string, string?> read, string prefix,
        ReferenceProofOptions proofOptions)
    {
        base.Register(services, read, prefix, proofOptions);
        FakeStub.Serve(new StubCall(ProviderOperations.GetPrices));
    }
}

/// <summary>
/// Its provider asks its API for the prices and for a subscription when it is built, before any operation is called
/// (kit FR-ST-04).
/// </summary>
public sealed class CallsItsApiWhenBuiltFixture : FakeFixture
{
    public override void Register(IServiceCollection services, Func<string, string?> read, string prefix,
        ReferenceProofOptions proofOptions)
    {
        var settings = ReadSettings(read, prefix);
        FakeStub.ProofOptions = StubProofOptions(proofOptions);
        services.AddSingleton<IBillingProvider>(provider =>
        {
            FakeStub.Serve(new StubCall(ProviderOperations.GetPrices));
            FakeStub.Serve(new StubCall(ProviderOperations.GetSubscriptionState));
            return Provider(provider, settings, proofOptions);
        });
    }
}

/// <summary>Named in mixed case (core BR-26).</summary>
public sealed class NamedInMixedCaseFixture : FakeFixture
{
    protected override string ProviderName => "Fake";
}

/// <summary>Has an empty name (core BR-26).</summary>
public sealed class NamedWithNothingFixture : FakeFixture
{
    protected override string ProviderName => "";
}

/// <summary>Has no name at all (core BR-26).</summary>
public sealed class UnnamedFixture : FakeFixture
{
    protected override string ProviderName => null!;
}

/// <summary>Named in two words (core BR-26).</summary>
public sealed class NamedWithASpaceFixture : FakeFixture
{
    protected override string ProviderName => "fake billing";
}

/// <summary>Named as two path segments (core BR-26).</summary>
public sealed class NamedWithASlashFixture : FakeFixture
{
    protected override string ProviderName => "fake/billing";
}

/// <summary>Named with a lowercase letter a URL must escape (core BR-26).</summary>
public sealed class NamedWithAnAccentFixture : FakeFixture
{
    protected override string ProviderName => "fáke";
}

/// <summary>Named as the path segment that means the parent, which no route can hold (core BR-26).</summary>
public sealed class NamedAsADotSegmentFixture : FakeFixture
{
    protected override string ProviderName => "..";
}

/// <summary>Named as the path segment that means the path it is in, which no route can hold either (core BR-26).</summary>
public sealed class NamedAsASingleDotFixture : FakeFixture
{
    protected override string ProviderName => ".";
}

/// <summary>
/// Named with every kind of character a path segment takes as it is: lowercase letters, digits, a hyphen, an
/// underscore, a dot and a tilde. No break.
/// </summary>
public sealed class NamedWithEveryKindOfCharacterFixture : FakeFixture
{
    protected override string ProviderName => "fake-2_billing.v1~";
}

/// <summary>
/// Its package checks its settings when its provider is built, not when it is registered: a missing or malformed one
/// fails then, with the library's start-up failure, and its logger is told which setting, never a value. No break.
/// </summary>
public class ChecksItsSettingsWhenBuiltFixture : FakeFixture
{
    public override void Register(IServiceCollection services, Func<string, string?> read, string prefix,
        ReferenceProofOptions proofOptions)
    {
        FakeStub.ProofOptions = StubProofOptions(proofOptions);
        services.AddSingleton<IBillingProvider>(provider =>
        {
            try
            {
                return Provider(provider, ReadSettings(read, prefix), proofOptions);
            }
            catch (InvalidOperationException failure)
            {
                Refused(provider.GetRequiredService<ILogger<FakeBillingProvider>>(), failure, read, prefix);
                throw;
            }
        });
    }

    /// <summary>What the package logs when it refuses to start: the failure's message, which names a setting.</summary>
    protected virtual void Refused(ILogger logger, InvalidOperationException failure, Func<string, string?> read,
        string prefix) => logger.LogError("Cannot start: {Problem}", failure.Message);
}

/// <summary>
/// The same package, which also logs the API key it was given when it refuses to start: a line written while it is
/// registered carries a key (kit BR-16).
/// </summary>
public sealed class LogsItsApiKeyWhenItRefusesToStartFixture : ChecksItsSettingsWhenBuiltFixture
{
    protected override void Refused(ILogger logger, InvalidOperationException failure, Func<string, string?> read,
        string prefix)
    {
        if (read($"{prefix}_API_KEY") is not { } apiKey)
        {
            return;
        }

        logger.LogError("Cannot start with the API key {ApiKey}: {Problem}", apiKey, failure.Message);
        LogLeaks.Wrote("the API key");
    }
}

/// <summary>
/// Its package takes a webhook secret only in its provider's form, <c>whsec_</c> and what follows, and refuses any
/// other when its provider is built, naming the setting and the form: no break.
/// </summary>
public class TakesAWebhookSecretInItsFormOnlyFixture : ChecksItsSettingsWhenBuiltFixture
{
    protected override FakeSettings ReadSettings(Func<string, string?> read, string prefix)
    {
        var settings = base.ReadSettings(read, prefix);
        return settings.WebhookSecret.StartsWith("whsec_", StringComparison.Ordinal)
            ? settings
            : throw new PrefixedSettings(read, prefix).Invalid("WEBHOOK_SECRET", "whsec_ and the secret");
    }
}

/// <summary>
/// The same package, which logs the webhook secret it refuses: a line written while it is registered carries a
/// secret (kit BR-16).
/// </summary>
public sealed class LogsTheWebhookSecretItRefusesFixture : TakesAWebhookSecretInItsFormOnlyFixture
{
    protected override void Refused(ILogger logger, InvalidOperationException failure, Func<string, string?> read,
        string prefix)
    {
        if (!failure.Message.Contains("WEBHOOK_SECRET is invalid", StringComparison.Ordinal))
        {
            return;
        }

        logger.LogError("Refusing the webhook secret {Secret}", read($"{prefix}_WEBHOOK_SECRET"));
        LogLeaks.Wrote("the webhook secret it refused");
    }
}
