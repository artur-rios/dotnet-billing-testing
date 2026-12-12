namespace ArturRios.Billing.Testing.Tests.Fakes;

/// <summary>The fake provider's stub: answers queued per operation, Ok when none is queued.</summary>
public sealed class FakeStub : IBillingProviderStub
{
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
