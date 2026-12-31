using System.Text.Json;

namespace ArturRios.Billing.Testing.Tests.Fakes;

/// <summary>
/// The fake provider's stub: answers queued per operation, Ok when none is queued, and the bodies of the fake
/// provider's events, which are JSON.
/// </summary>
public sealed class FakeStub : IBillingProviderStub
{
    /// <summary>The fake provider's id of the catalog plan's monthly price.</summary>
    public const string MonthlyPriceId = "price_month";

    /// <summary>The fake provider's id of the catalog plan's yearly price.</summary>
    public const string YearlyPriceId = "price_year";

    /// <summary>A price the fake provider has that no fixture's settings map.</summary>
    public const string UnmappedPriceId = "price_made_by_hand";

    private readonly Lock _gate = new();
    private readonly Dictionary<ProviderOperations, Queue<StubAnswer>> _answers = [];
    private readonly List<StubCall> _calls = [];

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
                }, 1, subscriptionEvent.CancelsAt?.ToUnixTimeSeconds())));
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
public sealed record FakeEvent(string? Id, string? Type, long Created, FakeSubscription? Subscription);

/// <summary>A subscription as the fake provider's events carry it.</summary>
/// <param name="Id">The subscription's id.</param>
/// <param name="Status">Its status, one of <c>trialing</c>, <c>active</c>, <c>past_due</c> and <c>canceled</c>.</param>
/// <param name="Price">The id of the price it is to.</param>
/// <param name="Quantity">Its number of seats.</param>
/// <param name="CancelAt">When it is set to cancel, in Unix seconds; null when it is not.</param>
public sealed record FakeSubscription(string Id, string Status, string Price, int Quantity, long? CancelAt);
