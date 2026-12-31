using ArturRios.Billing.Testing.Tests.Fakes;
using Xunit.Sdk;

namespace ArturRios.Billing.Testing.Tests.Suites;

/// <summary>The settings suite over any fixture; internal, so xUnit does not discover it.</summary>
internal sealed class SettingsConformanceOver<TFixture> : SettingsConformance<TFixture>
    where TFixture : IBillingProviderFixture, new();

/// <summary>A provider test project's derivation: the fake provider passes every settings check.</summary>
public sealed class FakeSettingsConformance : SettingsConformance<FakeFixture>;

[Trait("Category", "Unit")]
public class SettingsConformanceTests
{
    private const string Prefix = "SettingsAreReadUnderTheKitPrefix";
    private const string Missing = "AMissingRequiredSettingFailsRegistrationNamingIt";
    private const string NoValue = "NoRegistrationFailureShowsASettingsValue";
    private const string NoCall = "RegistrationMakesNoStubCall";
    private const string Name = "TheProvidersNameIsALowercasePathSegment";

    private const string NameExpected = "the provider's Name to be a non-empty lowercase identifier usable as a URL " +
                                        "path segment (lowercase letters, digits, '-', '.', '_' and '~'), but it is ";

    [Fact]
    public async Task GivenAProviderThatShowsAnotherSettingsValueWhenOneIsMissing_WhenTheSettingsSuiteRuns_ThenTheCheckFailsNamingCoreBr24()
    {
        // Given: the settings suite, derived over a fixture whose package says which API key it has when it refuses
        // to start
        var suite = new SettingsConformanceOver<ShowsItsApiKeyWhenASettingIsMissingFixture>();

        // When: the check of what a registration failure shows runs
        var failure = await Record.ExceptionAsync(suite.NoRegistrationFailureShowsASettingsValue);

        // Then: it fails, and says which rule was broken, by which registration, and never the value
        Assert.IsType<FailException>(failure);
        Assert.Matches("^Core BR-24 \\(missing or wrong setting\\): expected the failure of registration without the " +
                       "setting KIT_[0-9A-F]{8}_WEBHOOK_SECRET to show no setting's value, but it shows the value of " +
                       "the setting KIT_[0-9A-F]{8}_API_KEY\\.$", failure.Message);
        Assert.DoesNotContain("sk_fake_", failure.Message);
    }

    public static TheoryData<string, string, Func<Task>> RuleBreakingProviders => new()
    {
        // FR-ST-01: a setting read by a name the kit prefix is not part of
        { "Core BR-23", "registration to read every setting under the kit prefix KIT_", () => Over<ReadsASettingWithoutThePrefixFixture>().SettingsAreReadUnderTheKitPrefix() },
        { "Core BR-23", ", but it read FAKE_REGION", () => Over<ReadsASettingWithoutThePrefixFixture>().SettingsAreReadUnderTheKitPrefix() },
        { "Kit FR-PL-02", "every setting the fixture gives to be under the kit prefix KIT_", () => Over<GivesASettingOutsideThePrefixFixture>().SettingsAreReadUnderTheKitPrefix() },
        { "Kit FR-PL-02", ", but the setting FAKE_REGION is not", () => Over<GivesASettingOutsideThePrefixFixture>().SettingsAreReadUnderTheKitPrefix() },

        // AF-01: the settings offered without the kit prefix
        { "Core BR-23", "registration from the fixture's settings offered without the kit prefix, and none under it, to fail, but it succeeded", () => Over<FallsBackToSettingsWithoutThePrefixFixture>().SettingsAreReadUnderTheKitPrefix() },

        // AF-02: a required setting removed
        { "Core BR-24", "_WEBHOOK_SECRET to fail naming it, but it succeeded", () => Over<StartsWithoutItsWebhookSecretFixture>().AMissingRequiredSettingFailsRegistrationNamingIt() },
        { "Core BR-24", "_API_KEY to fail naming it, but it failed without naming it, with InvalidOperationException: A required setting is not set.", () => Over<NamesNoMissingSettingFixture>().AMissingRequiredSettingFailsRegistrationNamingIt() },
        { "Core BR-24", "_API_KEY to fail naming it, but it failed without naming it, with InvalidOperationException: The setting API_KEY is required and is not set.", () => Over<NamesAMissingSettingWithoutItsPrefixFixture>().AMissingRequiredSettingFailsRegistrationNamingIt() },
        { "Core BR-24", "registration without the setting KIT_", () => Over<NamesNoMissingSettingFixture>().AMissingRequiredSettingFailsRegistrationNamingIt() },
        { "Kit FR-PL-02", "the fixture's RequiredSettings to name at least one setting, but it names none", () => Over<NamesNoRequiredSettingFixture>().AMissingRequiredSettingFailsRegistrationNamingIt() },
        { "Kit FR-PL-02", "the fixture's RequiredSettings to name at least one setting, but it names none", () => Over<GivesNoRequiredSettingsFixture>().AMissingRequiredSettingFailsRegistrationNamingIt() },
        { "Kit FR-PL-02", "every setting the fixture's RequiredSettings names to be one of its Settings, but KIT_", () => Over<RequiresASettingItDoesNotGiveFixture>().AMissingRequiredSettingFailsRegistrationNamingIt() },
        { "Kit FR-PL-02", "_REGION is not", () => Over<RequiresASettingItDoesNotGiveFixture>().AMissingRequiredSettingFailsRegistrationNamingIt() },

        // AF-03: a failure that shows a setting's value
        { "Core BR-24", "_WEBHOOK_SECRET to show no setting's value, but it shows the value of the setting KIT_", () => Over<ShowsItsApiKeyWhenASettingIsMissingFixture>().NoRegistrationFailureShowsASettingsValue() },
        { "Core BR-24", "the failure of registration without the setting KIT_", () => Over<ShowsItsWebhookSecretInAnInnerFailureFixture>().NoRegistrationFailureShowsASettingsValue() },
        { "Core BR-24", "_API_KEY to show no setting's value, but it shows the value of the setting KIT_", () => Over<ShowsItsWebhookSecretInAnInnerFailureFixture>().NoRegistrationFailureShowsASettingsValue() },
        { "Core BR-24", "_API_KEY to show no setting's value, but it shows the value of the setting KIT_", () => Over<ListsTheValuesItHasWhenASettingIsMissingFixture>().NoRegistrationFailureShowsASettingsValue() },
        { "Core BR-24", "_REGION", () => Over<ShowsItsEightCharacterRegionFixture>().NoRegistrationFailureShowsASettingsValue() },
        { "Core BR-24", "the failure of registration with a value of the kit's own for the setting KIT_", () => Over<QuotesTheSettingItRefusesFixture>().NoRegistrationFailureShowsASettingsValue() },
        { "Core BR-24", "_PLANS to show no setting's value, but it shows the value the kit gave the setting KIT_", () => Over<QuotesTheSettingItRefusesFixture>().NoRegistrationFailureShowsASettingsValue() },

        // FR-ST-04: a call to the stub while the provider is registered, or built
        { "Kit FR-ST-04", "registering the provider to make no call to the stub, but the stub received GetPrices.", () => Over<CallsItsApiWhenRegisteredFixture>().RegistrationMakesNoStubCall() },
        { "Kit FR-ST-04", "registering the provider to make no call to the stub, but the stub received GetPrices, GetSubscriptionState.", () => Over<CallsItsApiWhenBuiltFixture>().RegistrationMakesNoStubCall() },

        // FR-ST-05: a name that is no lowercase path segment
        { "Core BR-26", NameExpected + "'Fake'.", () => Over<NamedInMixedCaseFixture>().TheProvidersNameIsALowercasePathSegment() },
        { "Core BR-26", NameExpected + "empty.", () => Over<NamedWithNothingFixture>().TheProvidersNameIsALowercasePathSegment() },
        { "Core BR-26", NameExpected + "null.", () => Over<UnnamedFixture>().TheProvidersNameIsALowercasePathSegment() },
        { "Core BR-26", NameExpected + "'fake billing'.", () => Over<NamedWithASpaceFixture>().TheProvidersNameIsALowercasePathSegment() },
        { "Core BR-26", NameExpected + "'fake/billing'.", () => Over<NamedWithASlashFixture>().TheProvidersNameIsALowercasePathSegment() },
        { "Core BR-26", NameExpected + "'fáke'.", () => Over<NamedWithAnAccentFixture>().TheProvidersNameIsALowercasePathSegment() },
        { "Core BR-26", NameExpected + "'..', a dot segment, which a URL resolves away.", () => Over<NamedAsADotSegmentFixture>().TheProvidersNameIsALowercasePathSegment() },
        { "Core BR-26", NameExpected + "'.', a dot segment, which a URL resolves away.", () => Over<NamedAsASingleDotFixture>().TheProvidersNameIsALowercasePathSegment() },

        // Kit BR-16: a line logged while a registration is refused
        { "Kit BR-16", "_WEBHOOK_SECRET carries the value of the setting KIT_", () => Over<LogsItsApiKeyWhenItRefusesToStartFixture>().AMissingRequiredSettingFailsRegistrationNamingIt() },
        { "Kit BR-16", "during registration with a value of the kit's own for the setting KIT_", () => Over<LogsTheWebhookSecretItRefusesFixture>().NoRegistrationFailureShowsASettingsValue() },
        { "Kit BR-16", "_WEBHOOK_SECRET carries a secret in its message", () => Over<LogsTheWebhookSecretItRefusesFixture>().NoRegistrationFailureShowsASettingsValue() }
    };

    [Theory]
    [MemberData(nameof(RuleBreakingProviders))]
    public async Task GivenAProviderBreakingARule_WhenItsCheckRuns_ThenTheCheckFailsNamingTheRuleAndTheRegistration(
        string rule, string fault, Func<Task> check)
    {
        // When
        var failure = await Record.ExceptionAsync(check);

        // Then
        Assert.IsType<FailException>(failure);
        Assert.StartsWith(rule, failure.Message);
        Assert.Contains(fault, failure.Message);
        AssertShowsNoValue(failure.Message);
    }

    [Fact]
    public async Task GivenAFailureThatNamesNoSettingAndShowsValues_WhenTheMissingSettingCheckFails_ThenItQuotesTheFailureWithoutTheValues()
    {
        // Given
        var suite = new SettingsConformanceOver<ListsTheValuesItHasWhenASettingIsMissingFixture>();

        // When
        var failure = await Record.ExceptionAsync(suite.AMissingRequiredSettingFailsRegistrationNamingIt);

        // Then: the provider's own message, with each value replaced by the name of its setting
        Assert.IsType<FailException>(failure);
        Assert.Matches("^Core BR-24 \\(missing or wrong setting\\): expected registration without the setting " +
                       "KIT_[0-9A-F]{8}_API_KEY to fail naming it, but it failed without naming it, with " +
                       "InvalidOperationException: Cannot start with only <the value of the setting " +
                       "KIT_[0-9A-F]{8}_WEBHOOK_SECRET>: a required setting is not set\\.\\.$", failure.Message);
        AssertShowsNoValue(failure.Message);
    }

    // Each wrong double, and the checks it must fail: every other check of the suite must pass against it.
    private static readonly Dictionary<Type, string[]> FailingChecks = new()
    {
        [typeof(ReadsASettingWithoutThePrefixFixture)] = [Prefix],
        [typeof(GivesASettingOutsideThePrefixFixture)] = [Prefix],
        [typeof(FallsBackToSettingsWithoutThePrefixFixture)] = [Prefix],
        [typeof(StartsWithoutItsWebhookSecretFixture)] = [Missing],
        [typeof(NamesNoMissingSettingFixture)] = [Missing],
        [typeof(NamesAMissingSettingWithoutItsPrefixFixture)] = [Missing],
        [typeof(NamesNoRequiredSettingFixture)] = [Missing],
        [typeof(GivesNoRequiredSettingsFixture)] = [Missing],
        [typeof(RequiresASettingItDoesNotGiveFixture)] = [Missing],
        [typeof(ShowsItsApiKeyWhenASettingIsMissingFixture)] = [NoValue],
        [typeof(ShowsItsWebhookSecretInAnInnerFailureFixture)] = [NoValue],
        [typeof(ShowsItsEightCharacterRegionFixture)] = [NoValue],
        [typeof(QuotesTheSettingItRefusesFixture)] = [NoValue],
        // It names no setting and shows the values of others: two rules, a check each
        [typeof(ListsTheValuesItHasWhenASettingIsMissingFixture)] = [Missing, NoValue],
        [typeof(CallsItsApiWhenRegisteredFixture)] = [NoCall],
        [typeof(CallsItsApiWhenBuiltFixture)] = [NoCall],
        [typeof(NamedInMixedCaseFixture)] = [Name],
        [typeof(NamedWithNothingFixture)] = [Name],
        [typeof(UnnamedFixture)] = [Name],
        [typeof(NamedWithASpaceFixture)] = [Name],
        [typeof(NamedWithASlashFixture)] = [Name],
        [typeof(NamedWithAnAccentFixture)] = [Name],
        [typeof(NamedAsADotSegmentFixture)] = [Name],
        [typeof(NamedAsASingleDotFixture)] = [Name],
        // The logging prohibition, held on every registration a check makes: the two checks that see it refuse to
        // start with an API key, and the one that gives it a webhook secret to refuse
        [typeof(LogsItsApiKeyWhenItRefusesToStartFixture)] = [Missing, NoValue],
        [typeof(LogsTheWebhookSecretItRefusesFixture)] = [NoValue],
        // It logs its API key when it is built, so every check's own registration leaks it
        [typeof(LogsItsApiKeyWhenBuiltFixture)] = [Prefix, Missing, NoValue, NoCall, Name],
        // A fixture whose own registration fails has no check to pass: each fails on the kit's rule for it
        [typeof(MissingKeyFixture)] = [Prefix, Missing, NoValue, NoCall, Name]
    };

    public static TheoryData<string, string> WrongDoubleChecks => Pairs(FailingChecks.Keys);

    [Theory]
    [MemberData(nameof(WrongDoubleChecks))]
    public async Task GivenAProviderBreakingOneRule_WhenEachCheckRuns_ThenOnlyTheChecksOfThatRuleFail(string fixture,
        string check)
    {
        // Given
        var fixtureType = FailingChecks.Keys.Single(type => type.Name == fixture);

        // When
        var failure = await RunAsync(fixtureType, check);

        // Then
        if (FailingChecks[fixtureType].Contains(check))
        {
            Assert.IsType<FailException>(failure);
            AssertShowsNoValue(failure.Message);
        }
        else
        {
            Assert.True(failure is null, $"{check} failed over {fixture}: {failure?.Message}");
        }
    }

    private static readonly Type[] ConformingVariants =
    [
        typeof(FakeFixture),
        typeof(SecondConfigurationFixture),
        // What a package requires is its own to say: one that needs its plan map too, and names it
        typeof(RequiresItsPlanMapFixture),
        // An optional setting left out, or mapping less of the catalog, is nothing to this suite
        typeof(UnmappedPlanFixture),
        typeof(MapsNoProductFixture),
        // A value shorter than eight characters is not looked for in a failure
        typeof(MentionsItsSevenCharacterRegionFixture),
        // Settings checked when the provider is built, not when it is registered, fail the registration all the same
        typeof(ChecksItsSettingsWhenBuiltFixture),
        // A package may refuse a setting for its form: the failure names it and shows nothing
        typeof(TakesAWebhookSecretInItsFormOnlyFixture),
        typeof(NamedWithEveryKindOfCharacterFixture),
        // An HTTP client registered for the provider's API, with an answer queued, is no call
        typeof(HttpStubFixture),
        typeof(SellsInTwoCurrenciesFixture),
        typeof(EmbeddedCheckoutFixture)
    ];

    public static TheoryData<string, string> ConformingVariantChecks => Pairs(ConformingVariants);

    [Theory]
    [MemberData(nameof(ConformingVariantChecks))]
    public async Task GivenAProviderKeepingTheContract_WhenACheckRuns_ThenItPasses(string fixture, string check)
    {
        // Given
        var fixtureType = ConformingVariants.Single(type => type.Name == fixture);

        // When
        var failure = await RunAsync(fixtureType, check);

        // Then
        Assert.True(failure is null, $"{check} failed over {fixture}: {failure?.Message}");
    }

    [Fact]
    public async Task GivenAFixtureWhoseOwnRegistrationFails_WhenASettingsCheckRuns_ThenItFailsNamingTheKitsRegistrationRule()
    {
        // Given: the registration every check starts with, from the fixture's settings under the kit prefix, fails
        var suite = new SettingsConformanceOver<MissingKeyFixture>();

        // When
        var failure = await Record.ExceptionAsync(suite.SettingsAreReadUnderTheKitPrefix);

        // Then
        Assert.IsType<FailException>(failure);
        Assert.StartsWith("Kit FR-PL-02 (fixture registration): expected the fixture to register from the settings " +
                          "it gave, but registering threw InvalidOperationException: The setting KIT_", failure.Message);
    }

    [Fact]
    public void GivenTheSettingsSuite_WhenItsChecksAreListed_ThenThereIsOneForEachRequirement()
    {
        // When / Then: FR-ST-02, FR-ST-03, FR-ST-04, FR-ST-01 and FR-ST-05
        Assert.Equal([Missing, NoValue, NoCall, Prefix, Name], Checks);
    }

    // A failure never shows a value: no key or secret of the fake fixture's, and no value the kit made.
    private static void AssertShowsNoValue(string failure)
    {
        Assert.DoesNotContain("sk_fake_", failure);
        Assert.DoesNotContain("whsec_", failure);
        Assert.DoesNotMatch("kit_[a-z]+_[0-9a-f]{8}", failure);
    }

    private static List<string> Checks => typeof(SettingsConformance<FakeFixture>).GetMethods()
        .Where(method => method.GetCustomAttributes(typeof(FactAttribute), true).Length > 0)
        .Select(method => method.Name).Order(StringComparer.Ordinal).ToList();

    private static TheoryData<string, string> Pairs(IEnumerable<Type> fixtures)
    {
        var data = new TheoryData<string, string>();
        foreach (var fixture in fixtures)
        {
            foreach (var check in Checks)
            {
                data.Add(fixture.Name, check);
            }
        }

        return data;
    }

    private static async Task<Exception?> RunAsync(Type fixture, string check)
    {
        var suiteType = typeof(SettingsConformanceOver<>).MakeGenericType(fixture);
        var suite = Activator.CreateInstance(suiteType)!;
        return await Record.ExceptionAsync(() => (Task)suiteType.GetMethod(check)!.Invoke(suite, null)!);
    }

    private static SettingsConformanceOver<TFixture> Over<TFixture>()
        where TFixture : IBillingProviderFixture, new() => new();
}
