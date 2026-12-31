using Xunit;

namespace ArturRios.Billing.Testing;

/// <summary>
/// The portal and price suite for a provider package: a portal session is an absolute URI; every entry of the
/// conformance catalog has one price, under the catalog's code, with an amount in every currency the provider
/// declares; and every price comes back in the contract's shape, with at least one amount, no currency twice, each a
/// whole number of minor units with a three-letter currency code, the one-off product's with no cycle (kit FR-PP-01,
/// core BR-22 and BR-42).
/// </summary>
/// <typeparam name="TFixture">The provider's fixture, created afresh for every check.</typeparam>
/// <remarks>
/// <para>
/// Derive it once per fixture in the provider's test project; xUnit runs every check. The currencies a price must
/// have an amount in are read from the capability declaration, never from the stub's answers, and compared whatever
/// their case. A declaration that lists no currency leaves no currency to look for, and every other assertion
/// stands. An amount in a currency the declaration does not list, and a price under a code the catalog does not
/// have, are not faults.
/// </para>
/// <para>
/// The kit queues <see cref="StubAnswer.Ok"/> for <see cref="ProviderOperations.CreatePortalSession"/>, which accepts
/// the session, and calls the operation with a customer id made for the check and no subscription id. It queues
/// <see cref="StubAnswer.Ok"/> for <see cref="ProviderOperations.GetPrices"/>, which lists a price for each cycle of
/// the catalog plan and for the catalog product, under the provider ids the fixture's settings map them to, each
/// with an amount in every currency the fixture's declaration lists.
/// </para>
/// <para>
/// <see cref="PriceAmount"/> and <see cref="Price"/> refuse, when created, a negative amount, a currency code that is
/// not three letters, a price with no amount and one with two amounts in the same currency, and an amount is a whole
/// number by its type: a package that builds such a price meets the library's <see cref="ArgumentException"/>, and
/// the check then fails under core BR-01 if the package lets it escape. The suite still reads every price it is
/// given for each of these, so one made around the constructors does not pass.
/// </para>
/// <para>
/// A check fails under core BR-01, naming the operation, when a call throws, whatever else the check asserts.
/// </para>
/// </remarks>
public abstract class PortalAndPriceConformance<TFixture> : ConformanceSuite<TFixture>
    where TFixture : IBillingProviderFixture, new()
{
    private const string Prices = nameof(ProviderOperations.GetPrices);

    /// <summary>
    /// FR-PP-01: <c>CreatePortalSessionAsync</c> answers Ok with an absolute URI when the stub accepts the portal
    /// session (kit FR-PP-01).
    /// </summary>
    [Fact]
    public Task APortalSessionIsAnAbsoluteUri() => CheckAsync(async check =>
    {
        var kit = new ProviderDriver(check);
        var answer = await kit.RunAsync(ProviderOperations.CreatePortalSession, StubAnswer.Ok());
        if (answer is not { Outcome: BillingOutcomes.Ok, Value: Uri { IsAbsoluteUri: true } })
        {
            Fail(KitRules.PortalSession,
                $"{ProviderOperations.CreatePortalSession} to answer Ok with an absolute URI when the stub accepts the portal session",
                answer is { Outcome: BillingOutcomes.Ok, Value: Uri }
                    ? "it answered Ok with a relative URI"
                    : $"it answered {answer}");
        }
    });

    /// <summary>
    /// FR-PP-02: <c>GetPricesAsync</c> returns one price for each cycle of the catalog plan and one for the catalog
    /// product, under the catalog's codes, neither none nor several (core BR-22), each with an amount in every
    /// currency the capability declaration lists (core BR-42).
    /// </summary>
    [Fact]
    public Task EveryCatalogEntryHasOnePriceInEveryDeclaredCurrency() => CheckAsync(async check =>
    {
        var kit = new ProviderDriver(check);
        var prices = await ListedAsync(kit);
        var catalog = check.Catalog;
        var declared = check.Capabilities.Currencies;
        // The product's price is found by its code alone: that it has no cycle is FR-PP-03's to say.
        var entries = catalog.PlanCycles
            .Select(cycle => (Entry: $"the catalog plan '{catalog.PlanCode}' ({cycle})",
                Listed: prices.Where(price => price?.Code == catalog.PlanCode && price.Cycle == cycle).ToList()))
            .Append((Entry: $"the catalog product '{catalog.ProductCode}'",
                Listed: prices.Where(price => price?.Code == catalog.ProductCode).ToList()));
        foreach (var (entry, listed) in entries)
        {
            if (listed.Count != 1)
            {
                Fail(ProviderRules.Price, $"{Prices} to list one price for {entry}",
                    listed.Count == 0 ? "it listed none" : $"it listed {listed.Count}");
            }

            // A price is read here only for its currencies: what else it must be has its own check (FR-PP-03).
            var lacking = declared.Where(currency => listed[0]!.Amounts?.Any(amount =>
                string.Equals(amount?.CurrencyCode, currency, StringComparison.OrdinalIgnoreCase)) != true).ToList();
            if (lacking.Count > 0)
            {
                Fail(ProviderRules.PriceCurrencies,
                    $"{Prices} to list, for {entry}, a price with an amount in every currency the declaration lists ({string.Join(", ", declared)})",
                    $"its price has none in {string.Join(", ", lacking)}");
            }
        }
    });

    /// <summary>
    /// FR-PP-03: every price <c>GetPricesAsync</c> returns carries at least one amount and no currency twice (core
    /// BR-42), each amount a whole number of minor units, zero or more, with a three-letter ISO 4217 currency code,
    /// and the one-off product's price has no cycle (core BR-22).
    /// </summary>
    [Fact]
    public Task EveryPriceComesBackInTheContractsShape() => CheckAsync(async check =>
    {
        var kit = new ProviderDriver(check);
        foreach (var price in await ListedAsync(kit))
        {
            if (price?.Amounts is not { Count: > 0 } amounts)
            {
                throw CheckLifecycle.Failure(ProviderRules.PriceCurrencies,
                    $"every price {Prices} lists to carry at least one amount",
                    price is null ? "the list holds a null in place of a price" : $"{Named(price)} carries none");
            }

            var named = Named(price);
            foreach (var amount in amounts)
            {
                if (amount is not { Amount: >= 0 })
                {
                    throw CheckLifecycle.Failure(ProviderRules.Price,
                        $"every amount {Prices} lists to be a whole number of minor units, zero or more",
                        amount is null ? $"{named} holds a null in place of an amount" : $"{named} has a negative amount");
                }

                if (amount.CurrencyCode is not { Length: 3 } code || !code.All(char.IsAsciiLetter))
                {
                    // The code is reported by what is wrong with it, never by what it holds.
                    var fault = amount.CurrencyCode switch
                    {
                        null => "no currency code",
                        { Length: 3 } => "a currency code that is not all letters",
                        var other => $"a currency code of {other.Length} characters"
                    };
                    Fail(ProviderRules.Price,
                        $"every amount {Prices} lists to carry a three-letter ISO 4217 currency code",
                        $"{named} has an amount with {fault}");
                }
            }

            if (amounts.GroupBy(amount => amount.CurrencyCode, StringComparer.OrdinalIgnoreCase)
                    .FirstOrDefault(currency => currency.Count() > 1) is { } twice)
            {
                Fail(ProviderRules.PriceCurrencies,
                    $"no price {Prices} lists to carry two amounts in the same currency",
                    $"{named} carries {twice.Count()} in {twice.Key}");
            }

            if (price.Code == check.Catalog.ProductCode && price.Cycle is { } productCycle)
            {
                Fail(ProviderRules.Price,
                    $"{Prices} to list the one-off product '{price.Code}' with no cycle",
                    $"it listed it with the cycle {productCycle}");
            }
        }
    });

    // A price as a failure names it: by its code and, for a plan's, its cycle.
    private static string Named(Price price) =>
        $"the price of '{price.Code}'{(price.Cycle is { } cycle ? $" ({cycle})" : "")}";

    // The prices the provider answers when the stub lists the catalog's: the check fails when it answers no list.
    private static async Task<IReadOnlyList<Price?>> ListedAsync(ProviderDriver kit)
    {
        var answer = await kit.RunAsync(ProviderOperations.GetPrices, StubAnswer.Ok());
        if (answer is not { Outcome: BillingOutcomes.Ok, Value: IReadOnlyList<Price?> prices })
        {
            throw CheckLifecycle.Failure(ProviderRules.Price,
                $"{Prices} to answer Ok with the prices when the stub lists a price for every catalog entry",
                $"it answered {answer}");
        }

        return prices;
    }
}
