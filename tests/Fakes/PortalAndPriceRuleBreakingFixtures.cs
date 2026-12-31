namespace ArturRios.Billing.Testing.Tests.Fakes;

/// <summary>A provider that sells in two currencies, which says so: every price has an amount in each.</summary>
public sealed class SellsInTwoCurrenciesFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => base.Capabilities with { Currencies = ["BRL", "USD"] };
}

/// <summary>A provider whose declaration writes its currency in lower case, which is the same currency.</summary>
public sealed class DeclaresItsCurrencyInLowerCaseFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => base.Capabilities with { Currencies = ["brl"] };
}

/// <summary>
/// A provider whose declaration lists no currency: the kit has no currency to look for, and its prices still have
/// their amounts.
/// </summary>
public sealed class DeclaresNoCurrencyFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => base.Capabilities with { Currencies = [] };

    protected override IReadOnlyList<string> StubCurrencies => ["BRL"];
}

/// <summary>A provider whose prices also have an amount in a currency it does not declare: never a break.</summary>
public sealed class SellsInAnUndeclaredCurrencyTooFixture : FakeFixture
{
    protected override IReadOnlyList<string> StubCurrencies => ["BRL", "USD"];
}

/// <summary>
/// A provider whose settings also map a product that is not in the catalog, which it lists a price for: never a
/// break.
/// </summary>
public sealed class MapsAProductOutsideTheCatalogFixture : FakeFixture
{
    public override IReadOnlyDictionary<string, string> Settings(string prefix, ConformanceCatalog catalog)
    {
        var settings = new Dictionary<string, string>(base.Settings(prefix, catalog));
        settings[$"{prefix}_PLANS"] += $",fake-extra:{FakeStub.UnmappedPriceId}";
        return settings;
    }
}

/// <summary>A provider whose prices are all zero, the least the contract allows: never a break.</summary>
public sealed class PricesEverythingAtZeroFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.PricesEverythingAtZero;
}

/// <summary>Its provider answers the portal with a relative address (UC-05 AF-01).</summary>
public sealed class AnswersARelativePortalAddressFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.AnswersARelativePortalAddress;
}

/// <summary>Its provider lists no price for the catalog plan's yearly cycle (UC-05 AF-02).</summary>
public sealed class LeavesOutYearlyPricesFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.LeavesOutYearlyPrices;
}

/// <summary>Its provider lists no price for the catalog product (UC-05 AF-02).</summary>
public sealed class LeavesOutProductPricesFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.LeavesOutProductPrices;
}

/// <summary>Its provider lists every price twice (FR-PP-02).</summary>
public sealed class ListsEveryPriceTwiceFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ListsEveryPriceTwice;
}

/// <summary>Its provider lists a null among its prices (FR-PP-03).</summary>
public sealed class ListsANullPriceFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ListsANullPrice;
}

/// <summary>Its provider lists the catalog product's price with a monthly cycle (FR-PP-03).</summary>
public sealed class PricesProductsMonthlyFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.PricesProductsMonthly;
}

/// <summary>Declared to sell in two currencies, its provider reports one amount per price (UC-05 AF-03).</summary>
public sealed class ReportsOneAmountPerPriceFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => base.Capabilities with { Currencies = ["BRL", "USD"] };

    protected override ProviderBreaks Breaks => ProviderBreaks.ReportsOneAmountPerPrice;
}

/// <summary>Its declaration lists a currency its prices are not sold in (UC-05 AF-03).</summary>
public sealed class DeclaresACurrencyItDoesNotSellInFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => base.Capabilities with { Currencies = ["BRL", "USD"] };

    protected override IReadOnlyList<string> StubCurrencies => ["BRL"];
}

/// <summary>
/// Its provider reads every amount as negative, and the library's refusal of such an amount escapes it (UC-05 AF-02,
/// as the library lets it happen: core BR-01).
/// </summary>
public sealed class ReadsAmountsAsNegativeFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ReadsAmountsAsNegative;
}

/// <summary>Its provider answers prices with an amount of minus one, forged (UC-05 AF-02).</summary>
public sealed class ForgesNegativeAmountsFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ForgesNegativeAmounts;
}

/// <summary>Its provider answers prices with a currency code of two letters, forged (UC-05 AF-02).</summary>
public sealed class ForgesTwoLetterCurrenciesFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ForgesTwoLetterCurrencies;
}

/// <summary>Its provider answers prices with a currency code of four letters, forged (UC-05 AF-02).</summary>
public sealed class ForgesFourLetterCurrenciesFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ForgesFourLetterCurrencies;
}

/// <summary>Its provider answers prices with a currency code of two letters and a digit, forged (UC-05 AF-02).</summary>
public sealed class ForgesCurrenciesWithADigitFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ForgesCurrenciesWithADigit;
}

/// <summary>Its provider answers prices whose amounts have no currency code, forged (UC-05 AF-02).</summary>
public sealed class ForgesAmountsWithNoCurrencyFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ForgesAmountsWithNoCurrency;
}

/// <summary>Its provider answers prices holding a null in place of an amount, forged (UC-05 AF-02).</summary>
public sealed class ForgesNullAmountsFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ForgesNullAmounts;
}

/// <summary>Its provider answers prices with no amount, forged (UC-05 AF-03).</summary>
public sealed class ForgesPricesWithNoAmountFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ForgesPricesWithNoAmount;
}

/// <summary>Its provider answers prices with no list of amounts at all, forged (UC-05 AF-03).</summary>
public sealed class ForgesPricesWithNoAmountListFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ForgesPricesWithNoAmountList;
}

/// <summary>Its provider answers prices with two amounts in the same currency, forged (UC-05 AF-03).</summary>
public sealed class ForgesTwoAmountsInOneCurrencyFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ForgesTwoAmountsInOneCurrency;
}
