using System.Text.Json;

namespace ArturRios.Billing.Testing.Tests.Fakes;

/// <summary>
/// The fake provider's stub: answers queued per operation, Ok when none is queued, the bodies of the fake provider's
/// events, which are JSON, one that is cut short, and the prices the fake provider's API lists, in the currencies its
/// fixture says it sells in. A checkout's reference and proof are read from the metadata of the request, and an
/// event's written into its metadata, under the field names of the reference proof options its fixture tells it.
/// </summary>
/// <param name="currencies">The currencies the stub's prices are sold in, read each time they are listed.</param>
public sealed class FakeStub(Func<IReadOnlyList<string>> currencies) : IBillingProviderStub
{
    /// <summary>The fake provider's id of the catalog plan's monthly price.</summary>
    public const string MonthlyPriceId = "price_month";

    /// <summary>The fake provider's id of the catalog plan's yearly price.</summary>
    public const string YearlyPriceId = "price_year";

    /// <summary>The fake provider's id of the catalog product's price.</summary>
    public const string ProductPriceId = "price_once";

    /// <summary>A price the fake provider has that the conforming fixture's settings do not map.</summary>
    public const string UnmappedPriceId = "price_made_by_hand";

    private readonly Lock _gate = new();
    private readonly Dictionary<ProviderOperations, Queue<StubAnswer>> _answers = [];
    private readonly List<StubCall> _calls = [];

    /// <summary>
    /// The reference proof options the stub goes by, which its fixture tells it when the kit registers the provider:
    /// the library's defaults until then.
    /// </summary>
    public ReferenceProofOptions ProofOptions { get; set; } = ReferenceProofOptions.Default;

    public IReadOnlyList<StubCall> Calls
    {
        get
        {
            lock (_gate)
            {
                return [.. _calls];
            }
        }
    }

    /// <summary>
    /// The prices the fake provider's API lists when it answers Ok: the catalog plan's two, the catalog product's and
    /// one made by hand, each with an amount, in minor units, in every currency the stub sells in.
    /// </summary>
    public IReadOnlyList<FakePrice> PriceList
    {
        get
        {
            var sold = currencies();
            return
            [
                Listed(MonthlyPriceId, 1990), Listed(YearlyPriceId, 19900), Listed(ProductPriceId, 4990),
                Listed(UnmappedPriceId, 100)
            ];

            FakePrice Listed(string id, long amount) =>
                new(id, [.. sold.Select(currency => new FakeAmount(amount, currency))]);
        }
    }

    public void Answer(ProviderOperations operation, StubAnswer answer)
    {
        ArgumentNullException.ThrowIfNull(answer);
        lock (_gate)
        {
            if (!_answers.TryGetValue(operation, out var queue))
            {
                _answers[operation] = queue = new Queue<StubAnswer>();
            }

            queue.Enqueue(answer);
        }
    }

    public string SubscriptionEventBody(StubSubscriptionEvent subscriptionEvent)
    {
        ArgumentNullException.ThrowIfNull(subscriptionEvent);
        return JsonSerializer.Serialize(new FakeEvent(subscriptionEvent.EventId, "subscription.updated",
            subscriptionEvent.OccurredAt.ToUnixTimeSeconds(),
            new FakeSubscription(subscriptionEvent.SubscriptionId, subscriptionEvent.RawStatus,
                (subscriptionEvent.PlanCode, subscriptionEvent.Cycle) switch
                {
                    (null, _) => UnmappedPriceId,
                    (_, BillingCycles.Yearly) => YearlyPriceId,
                    _ => MonthlyPriceId
                }, 1, subscriptionEvent.CancelsAt?.ToUnixTimeSeconds(),
                Metadata(subscriptionEvent.Reference, subscriptionEvent.Proof))));
    }

    public string PurchaseEventBody(StubPurchaseEvent purchaseEvent)
    {
        ArgumentNullException.ThrowIfNull(purchaseEvent);
        return JsonSerializer.Serialize(new FakeEvent(purchaseEvent.EventId, "purchase.completed",
            purchaseEvent.OccurredAt.ToUnixTimeSeconds(), null,
            new FakePurchase(purchaseEvent.PurchaseId, ProductPriceId, 1, 4990, currencies().FirstOrDefault() ?? "BRL",
                Metadata(purchaseEvent.Reference, purchaseEvent.Proof))));
    }

    /// <summary>The fake provider's events are JSON objects: this one stops before its type.</summary>
    public string MalformedEventBody() => "{\"Id\":\"evt_malformed\",\"Type\":";

    /// <summary>
    /// The call the stub records for a request to open a checkout: the email it was sent, and the reference and the
    /// proof it finds in the request's metadata under the field names it goes by, each null when the metadata has no
    /// such field.
    /// </summary>
    public StubCall Checkout(string? customerEmail, IReadOnlyDictionary<string, string> metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        return new StubCall(ProviderOperations.CreateCheckout)
        {
            CustomerEmail = customerEmail,
            Reference = metadata.GetValueOrDefault(ProofOptions.ReferenceField),
            Proof = metadata.GetValueOrDefault(ProofOptions.ProofField)
        };
    }

    // The metadata an event carries back from its checkout: the reference and the proof, each under its field name
    // and only when the kit gives it; none at all when it gives neither.
    private Dictionary<string, string>? Metadata(string? reference, string? proof)
    {
        var metadata = new Dictionary<string, string>();
        if (reference is not null)
        {
            metadata[ProofOptions.ReferenceField] = reference;
        }

        if (proof is not null)
        {
            metadata[ProofOptions.ProofField] = proof;
        }

        return metadata.Count == 0 ? null : metadata;
    }

    public StubAnswer Serve(StubCall call)
    {
        lock (_gate)
        {
            _calls.Add(call);
            return _answers.TryGetValue(call.Operation, out var queue) && queue.Count > 0
                ? queue.Dequeue()
                : StubAnswer.Ok();
        }
    }
}

/// <summary>An event as the fake provider sends it.</summary>
/// <param name="Id">The event's id.</param>
/// <param name="Type">The event's type.</param>
/// <param name="Created">When it happened, in Unix seconds.</param>
/// <param name="Subscription">The subscription it is about, if any.</param>
/// <param name="Purchase">The one-off purchase it is about, if any.</param>
public sealed record FakeEvent(string? Id, string? Type, long Created, FakeSubscription? Subscription,
    FakePurchase? Purchase = null);

/// <summary>A one-off purchase as the fake provider's events carry it.</summary>
/// <param name="Id">The purchase's id.</param>
/// <param name="Price">The id of the price that was paid.</param>
/// <param name="Quantity">The number of units bought.</param>
/// <param name="Amount">What was paid, in the currency's minor units.</param>
/// <param name="Currency">The currency's ISO 4217 code.</param>
/// <param name="Metadata">What its checkout carried, the reference and its proof among it; null when it carried nothing.</param>
public sealed record FakePurchase(string Id, string Price, int Quantity, long Amount, string Currency,
    Dictionary<string, string>? Metadata = null);

/// <summary>A subscription as the fake provider's events carry it.</summary>
/// <param name="Id">The subscription's id.</param>
/// <param name="Status">Its status, one of <c>trialing</c>, <c>active</c>, <c>past_due</c> and <c>canceled</c>.</param>
/// <param name="Price">The id of the price it is to.</param>
/// <param name="Quantity">Its number of seats.</param>
/// <param name="CancelAt">When it is set to cancel, in Unix seconds; null when it is not.</param>
/// <param name="Metadata">What its checkout carried, the reference and its proof among it; null when it carried nothing.</param>
public sealed record FakeSubscription(string Id, string Status, string Price, int Quantity, long? CancelAt,
    Dictionary<string, string>? Metadata = null);

/// <summary>A price as the fake provider's API lists it.</summary>
/// <param name="Id">The price's id, which a plan map holds or not.</param>
/// <param name="Amounts">What it costs, in each currency it is sold in.</param>
public sealed record FakePrice(string Id, IReadOnlyList<FakeAmount> Amounts);

/// <summary>What a price costs in one currency, as the fake provider's API lists it.</summary>
/// <param name="Amount">The amount, in the currency's minor units.</param>
/// <param name="Currency">The currency's ISO 4217 code.</param>
public sealed record FakeAmount(long Amount, string Currency);
