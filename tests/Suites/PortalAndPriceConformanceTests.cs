using ArturRios.Billing.Testing.Tests.Fakes;
using Xunit.Sdk;

namespace ArturRios.Billing.Testing.Tests.Suites;

/// <summary>The portal and price suite over any fixture; internal, so xUnit does not discover it.</summary>
internal sealed class PortalAndPriceConformanceOver<TFixture> : PortalAndPriceConformance<TFixture>
    where TFixture : IBillingProviderFixture, new();

/// <summary>A provider test project's derivation: the fake provider passes every portal and price check.</summary>
public sealed class FakePortalAndPriceConformance : PortalAndPriceConformance<FakeFixture>;

[Trait("Category", "Unit")]
public class PortalAndPriceConformanceTests
{
    private const string PricesOk =
        "GetPrices to answer Ok with the prices when the stub lists a price for every catalog entry";

    private const string PortalOk =
        "CreatePortalSession to answer Ok with an absolute URI when the stub accepts the portal session";

    private const string InEveryCurrency =
        "GetPrices to list, for the catalog plan 'kit-plan' (Monthly), a price with an amount in every currency the declaration lists";

    private const string WholeAmounts = "every amount GetPrices lists to be a whole number of minor units, zero or more";

    private const string ThreeLetters = "every amount GetPrices lists to carry a three-letter ISO 4217 currency code";

    private const string AtLeastOne = "every price GetPrices lists to carry at least one amount";

    [Fact]
    public async Task GivenAProviderThatAnswersARelativePortalAddress_WhenThePortalAndPriceSuiteRuns_ThenTheCheckFailsNamingThePortalRequirement()
    {
        // Given: the portal and price suite, derived over a fixture whose provider answers the portal with a relative address
        var suite = new PortalAndPriceConformanceOver<AnswersARelativePortalAddressFixture>();

        // When: the portal check runs
        var failure = await Record.ExceptionAsync(suite.APortalSessionIsAnAbsoluteUri);

        // Then: it fails, and says which requirement was broken and by which operation
        Assert.IsType<FailException>(failure);
        Assert.Contains("Kit FR-PP-01", failure.Message);
        Assert.Contains("CreatePortalSession", failure.Message);
    }

    public static TheoryData<string, string, Func<Task>> RuleBreakingProviders => new()
    {
        // AF-01: a portal answer that is not an absolute URI, or no portal answer at all
        { "Kit FR-PP-01", $"{PortalOk}, but it answered Ok with a relative URI", () => Over<AnswersARelativePortalAddressFixture>().APortalSessionIsAnAbsoluteUri() },
        { "Kit FR-PP-01", $"{PortalOk}, but it answered Ok with no value", () => Over<OkWithoutValueFixture>().APortalSessionIsAnAbsoluteUri() },
        { "Kit FR-PP-01", $"{PortalOk}, but it answered Unavailable", () => Over<OkAsUnavailableFixture>().APortalSessionIsAnAbsoluteUri() },

        // AF-02: a catalog entry with no price, or with more than the one the contract gives it
        { "Core BR-22", "GetPrices to list one price for the catalog plan 'kit-plan' (Yearly), but it listed none", () => Over<LeavesOutYearlyPricesFixture>().EveryCatalogEntryHasOnePriceInEveryDeclaredCurrency() },
        { "Core BR-22", "GetPrices to list one price for the catalog product 'kit-product', but it listed none", () => Over<LeavesOutProductPricesFixture>().EveryCatalogEntryHasOnePriceInEveryDeclaredCurrency() },
        { "Core BR-22", "GetPrices to list one price for the catalog plan 'kit-plan' (Monthly), but it listed 2", () => Over<ListsEveryPriceTwiceFixture>().EveryCatalogEntryHasOnePriceInEveryDeclaredCurrency() },
        { "Core BR-22", $"{PricesOk}, but it answered Unavailable", () => Over<OkAsUnavailableFixture>().EveryCatalogEntryHasOnePriceInEveryDeclaredCurrency() },
        { "Core BR-22", $"{PricesOk}, but it answered Ok with no value", () => Over<OkWithoutValueFixture>().EveryCatalogEntryHasOnePriceInEveryDeclaredCurrency() },
        // UC-01 AF-03: a catalog code the fixture's settings do not map has no price, and the failure names the code
        { "Core BR-22", "GetPrices to list one price for the catalog plan 'kit-plan' (Monthly), but it listed none", () => Over<UnmappedPlanFixture>().EveryCatalogEntryHasOnePriceInEveryDeclaredCurrency() },

        // AF-02: an amount of minus one, and a currency of two or four letters, or not of letters; a fractional amount
        // the contract's type rules out
        { "Core BR-22", $"{WholeAmounts}, but the price of 'kit-plan' (Monthly) has a negative amount", () => Over<ForgesNegativeAmountsFixture>().EveryPriceComesBackInTheContractsShape() },
        { "Core BR-22", $"{WholeAmounts}, but the price of 'kit-plan' (Monthly) holds a null in place of an amount", () => Over<ForgesNullAmountsFixture>().EveryPriceComesBackInTheContractsShape() },
        { "Core BR-22", $"{ThreeLetters}, but the price of 'kit-plan' (Monthly) has an amount with a currency code of 2 characters", () => Over<ForgesTwoLetterCurrenciesFixture>().EveryPriceComesBackInTheContractsShape() },
        { "Core BR-22", $"{ThreeLetters}, but the price of 'kit-plan' (Monthly) has an amount with a currency code of 4 characters", () => Over<ForgesFourLetterCurrenciesFixture>().EveryPriceComesBackInTheContractsShape() },
        { "Core BR-22", $"{ThreeLetters}, but the price of 'kit-plan' (Monthly) has an amount with a currency code that is not all letters", () => Over<ForgesCurrenciesWithADigitFixture>().EveryPriceComesBackInTheContractsShape() },
        { "Core BR-22", $"{ThreeLetters}, but the price of 'kit-plan' (Monthly) has an amount with no currency code", () => Over<ForgesAmountsWithNoCurrencyFixture>().EveryPriceComesBackInTheContractsShape() },
        { "Core BR-22", $"{PricesOk}, but it answered Unavailable", () => Over<OkAsUnavailableFixture>().EveryPriceComesBackInTheContractsShape() },
        { "Core BR-22", $"{PricesOk}, but it answered Ok with no value", () => Over<OkWithoutValueFixture>().EveryPriceComesBackInTheContractsShape() },

        // FR-PP-03: the one-off product's price with a cycle
        { "Core BR-22", "GetPrices to list the one-off product 'kit-product' with no cycle, but it listed it with the cycle Monthly", () => Over<PricesProductsMonthlyFixture>().EveryPriceComesBackInTheContractsShape() },

        // AF-03: a price without a declared currency
        { "Core BR-42", $"{InEveryCurrency} (BRL, USD), but its price has none in USD", () => Over<ReportsOneAmountPerPriceFixture>().EveryCatalogEntryHasOnePriceInEveryDeclaredCurrency() },
        { "Core BR-42", $"{InEveryCurrency} (BRL, USD), but its price has none in USD", () => Over<DeclaresACurrencyItDoesNotSellInFixture>().EveryCatalogEntryHasOnePriceInEveryDeclaredCurrency() },
        { "Core BR-42", $"{InEveryCurrency} (BRL), but its price has none in BRL", () => Over<ForgesTwoLetterCurrenciesFixture>().EveryCatalogEntryHasOnePriceInEveryDeclaredCurrency() },
        { "Core BR-42", $"{InEveryCurrency} (BRL), but its price has none in BRL", () => Over<ForgesAmountsWithNoCurrencyFixture>().EveryCatalogEntryHasOnePriceInEveryDeclaredCurrency() },
        { "Core BR-42", $"{InEveryCurrency} (BRL), but its price has none in BRL", () => Over<ForgesNullAmountsFixture>().EveryCatalogEntryHasOnePriceInEveryDeclaredCurrency() },

        // AF-03: a price with no amount, in either check
        { "Core BR-42", $"{AtLeastOne}, but the price of 'kit-plan' (Monthly) carries none", () => Over<ForgesPricesWithNoAmountFixture>().EveryPriceComesBackInTheContractsShape() },
        { "Core BR-42", $"{AtLeastOne}, but the price of 'kit-plan' (Monthly) carries none", () => Over<ForgesPricesWithNoAmountListFixture>().EveryPriceComesBackInTheContractsShape() },
        { "Core BR-42", $"{AtLeastOne}, but the list holds a null in place of a price", () => Over<ListsANullPriceFixture>().EveryPriceComesBackInTheContractsShape() },
        { "Core BR-42", $"{InEveryCurrency} (BRL), but its price has none in BRL", () => Over<ForgesPricesWithNoAmountFixture>().EveryCatalogEntryHasOnePriceInEveryDeclaredCurrency() },
        { "Core BR-42", $"{InEveryCurrency} (BRL), but its price has none in BRL", () => Over<ForgesPricesWithNoAmountListFixture>().EveryCatalogEntryHasOnePriceInEveryDeclaredCurrency() },

        // AF-03: a price with two amounts in the same currency
        { "Core BR-42", "no price GetPrices lists to carry two amounts in the same currency, but the price of 'kit-plan' (Monthly) carries 2 in BRL", () => Over<ForgesTwoAmountsInOneCurrencyFixture>().EveryPriceComesBackInTheContractsShape() },

        // A price the library refuses to build, whose refusal escapes the provider: a call that throws fails under core BR-01
        { "Core BR-01", "GetPrices to answer a billing result when the stub answers Ok, but it threw ArgumentException", () => Over<ReadsAmountsAsNegativeFixture>().EveryCatalogEntryHasOnePriceInEveryDeclaredCurrency() },
        { "Core BR-01", "GetPrices to answer a billing result when the stub answers Ok, but it threw ArgumentException", () => Over<ReadsAmountsAsNegativeFixture>().EveryPriceComesBackInTheContractsShape() }
    };

    [Theory]
    [MemberData(nameof(RuleBreakingProviders))]
    public async Task GivenAProviderBreakingARule_WhenItsCheckRuns_ThenTheCheckFailsNamingTheRule(string rule,
        string fault, Func<Task> check)
    {
        // When
        var failure = await Record.ExceptionAsync(check);

        // Then
        Assert.IsType<FailException>(failure);
        Assert.Contains(rule, failure.Message);
        Assert.Contains(fault, failure.Message);
    }

    public static TheoryData<string, Func<Task>> ChecksAnotherRuleDoesNotFail => new()
    {
        // The portal and the prices are checked apart
        { "the portal check", () => Over<LeavesOutYearlyPricesFixture>().APortalSessionIsAnAbsoluteUri() },
        { "the portal check", () => Over<ReadsAmountsAsNegativeFixture>().APortalSessionIsAnAbsoluteUri() },
        { "the portal check", () => Over<UnmappedPlanFixture>().APortalSessionIsAnAbsoluteUri() },
        { "the catalog check", () => Over<AnswersARelativePortalAddressFixture>().EveryCatalogEntryHasOnePriceInEveryDeclaredCurrency() },
        { "the shape check", () => Over<AnswersARelativePortalAddressFixture>().EveryPriceComesBackInTheContractsShape() },
        // The prices that are listed keep the contract's shape, whichever are missing, repeated or short of a currency
        { "the shape check", () => Over<LeavesOutYearlyPricesFixture>().EveryPriceComesBackInTheContractsShape() },
        { "the shape check", () => Over<LeavesOutProductPricesFixture>().EveryPriceComesBackInTheContractsShape() },
        { "the shape check", () => Over<ListsEveryPriceTwiceFixture>().EveryPriceComesBackInTheContractsShape() },
        { "the shape check", () => Over<ReportsOneAmountPerPriceFixture>().EveryPriceComesBackInTheContractsShape() },
        { "the shape check", () => Over<DeclaresACurrencyItDoesNotSellInFixture>().EveryPriceComesBackInTheContractsShape() },
        { "the shape check", () => Over<UnmappedPlanFixture>().EveryPriceComesBackInTheContractsShape() },
        // Every catalog entry has its price in the declared currency, whatever else the price carries
        { "the catalog check", () => Over<PricesProductsMonthlyFixture>().EveryCatalogEntryHasOnePriceInEveryDeclaredCurrency() },
        { "the catalog check", () => Over<ForgesNegativeAmountsFixture>().EveryCatalogEntryHasOnePriceInEveryDeclaredCurrency() },
        { "the catalog check", () => Over<ForgesTwoAmountsInOneCurrencyFixture>().EveryCatalogEntryHasOnePriceInEveryDeclaredCurrency() },
        { "the catalog check", () => Over<ListsANullPriceFixture>().EveryCatalogEntryHasOnePriceInEveryDeclaredCurrency() }
    };

    [Theory]
    [MemberData(nameof(ChecksAnotherRuleDoesNotFail))]
    public async Task GivenAProviderBreakingOneRule_WhenACheckOfAnotherRuleRuns_ThenItPasses(string check,
        Func<Task> run)
    {
        // When
        var failure = await Record.ExceptionAsync(run);

        // Then
        Assert.True(failure is null, $"{check} failed: {failure?.Message}");
    }

    private static readonly Dictionary<string, Type> DeclaredVariants = new()
    {
        ["the conforming provider"] = typeof(PortalAndPriceConformanceOver<FakeFixture>),
        ["a second configuration"] = typeof(PortalAndPriceConformanceOver<SecondConfigurationFixture>),
        ["a provider that sells in two currencies"] = typeof(PortalAndPriceConformanceOver<SellsInTwoCurrenciesFixture>),
        ["a provider whose declaration writes its currency in lower case"] =
            typeof(PortalAndPriceConformanceOver<DeclaresItsCurrencyInLowerCaseFixture>),
        ["a provider that declares no currency"] = typeof(PortalAndPriceConformanceOver<DeclaresNoCurrencyFixture>),
        ["a provider whose prices also have an undeclared currency"] =
            typeof(PortalAndPriceConformanceOver<SellsInAnUndeclaredCurrencyTooFixture>),
        ["a provider that also lists a product outside the catalog"] =
            typeof(PortalAndPriceConformanceOver<MapsAProductOutsideTheCatalogFixture>),
        ["a provider whose prices are all zero"] = typeof(PortalAndPriceConformanceOver<PricesEverythingAtZeroFixture>)
    };

    public static TheoryData<string, string> DeclaredVariantChecks
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var variant in DeclaredVariants.Keys)
            {
                foreach (var check in Checks)
                {
                    data.Add(variant, check);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(DeclaredVariantChecks))]
    public async Task GivenAProviderKeepingTheContractAsItDeclares_WhenACheckRuns_ThenItPasses(string variant,
        string check)
    {
        // Given
        var suiteType = DeclaredVariants[variant];
        var suite = Activator.CreateInstance(suiteType)!;

        // When
        var failure = await Record.ExceptionAsync(() => (Task)suiteType.GetMethod(check)!.Invoke(suite, null)!);

        // Then
        Assert.Null(failure);
    }

    [Fact]
    public void GivenThePortalAndPriceSuite_WhenItsChecksAreListed_ThenThereIsOneForEachRequirement()
    {
        // When / Then: FR-PP-01 to FR-PP-03
        Assert.Equal(
        [
            "APortalSessionIsAnAbsoluteUri",
            "EveryCatalogEntryHasOnePriceInEveryDeclaredCurrency",
            "EveryPriceComesBackInTheContractsShape"
        ], Checks);
    }

    private static List<string> Checks => typeof(PortalAndPriceConformance<FakeFixture>).GetMethods()
        .Where(method => method.GetCustomAttributes(typeof(FactAttribute), true).Length > 0)
        .Select(method => method.Name).Order(StringComparer.Ordinal).ToList();

    private static PortalAndPriceConformanceOver<TFixture> Over<TFixture>()
        where TFixture : IBillingProviderFixture, new() => new();
}
