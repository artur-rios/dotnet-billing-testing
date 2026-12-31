using Xunit;

namespace ArturRios.Billing.Testing;

/// <summary>
/// The subscription suite for a provider package: a subscription's status, read from a signed event, maps to its
/// declared neutral state and keeps the raw status, and one the declaration does not list is Unknown; a provider id
/// outside the plan map is reported with no plan code; a scheduled cancellation is reported with its time; only the
/// provider's own word answers Canceled when the app asks; the library's own refusals of a plan change and of a
/// quantity change are answered before any call; and a cancellation reaches the provider's API with the timing asked
/// (core BR-11 to BR-13, BR-17, BR-20, BR-21, BR-29 and BR-49).
/// </summary>
/// <typeparam name="TFixture">The provider's fixture, created afresh for every check.</typeparam>
/// <remarks>
/// <para>
/// Derive it once per fixture in the provider's test project; xUnit runs every check. Every expectation that depends
/// on the provider is read from its capability declaration, never from the stub's answers. A declaration that lists
/// no subscription status leaves the two checks of the declared statuses nothing to assert, and they pass without
/// calling the provider, so a package's test run skips nothing.
/// </para>
/// <para>
/// An event is a body the stub builds with <see cref="IBillingProviderStub.SubscriptionEventBody"/>, which the kit
/// signs with the fixture's signer at the check's clock and hands to <see cref="IBillingProvider.ReadWebhook"/> at
/// that clock's <c>now</c>. It is about a subscription to the catalog plan, monthly, with an event id and a
/// subscription id made for it. Unless the check is about the status, it carries a declared status whose state is
/// Active or, when the declaration lists none, the first that is not Canceled, then the first it lists, then a status
/// of the kit's own. A subscription scheduled to cancel is said to cancel 30 days after the check's clock.
/// </para>
/// <para>
/// The kit tells the stub what a subscription is with <see cref="StubAnswer.Status"/>, queued for
/// <see cref="ProviderOperations.GetSubscriptionState"/>: the subscription that call names has that status. The stub
/// accepts a cancellation with <see cref="StubAnswer.Ok"/> and records the timing the request asked for in
/// <see cref="StubCall.CancellationTiming"/>.
/// </para>
/// <para>
/// A check fails under core BR-01, naming the operation, or <c>ReadWebhook</c> for an event, when a call throws,
/// whatever else the check asserts.
/// </para>
/// </remarks>
public abstract class SubscriptionConformance<TFixture> : ConformanceSuite<TFixture>
    where TFixture : IBillingProviderFixture, new()
{
    private const string ReadWebhook = nameof(IBillingProvider.ReadWebhook);

    private static readonly TimeSpan CancelsIn = TimeSpan.FromDays(30);

    /// <summary>
    /// FR-SU-01: every subscription status the declaration lists, read from a signed subscription event, maps to its
    /// declared neutral state and keeps the raw status exactly as the event carried it (core BR-11 and BR-12).
    /// </summary>
    [Fact]
    public Task EveryDeclaredSubscriptionStatusMapsToItsDeclaredState() => CheckAsync(check =>
    {
        var kit = new ProviderDriver(check);
        foreach (var status in check.Capabilities.SubscriptionStatuses)
        {
            var source = $"a signed event with the declared status '{status.RawStatus}'";
            var read = kit.ReadSigned(kit.SubscriptionEvent(status.RawStatus), $"for {source}");
            if (Subscription(read) is not { } subscription || subscription.State != status.State ||
                subscription.RawStatus != status.RawStatus)
            {
                Fail(ProviderRules.SubscriptionState,
                    $"{ReadWebhook} to read a subscription in the state {status.State} with the raw status '{status.RawStatus}' from {source}",
                    $"it read {ProviderDriver.Described(read)}");
            }
        }

        return Task.CompletedTask;
    });

    /// <summary>
    /// FR-SU-02: a subscription status the declaration does not list, read from a signed subscription event, maps to
    /// Unknown, never a guess, and keeps the raw status exactly as the event carried it (core BR-11 and BR-12).
    /// </summary>
    [Fact]
    public Task AnUndeclaredSubscriptionStatusIsUnknownWithItsRawStatus() => CheckAsync(check =>
    {
        var kit = new ProviderDriver(check);
        var undeclared = kit.Next("status");
        var read = kit.ReadSigned(kit.SubscriptionEvent(undeclared),
            "for a signed subscription event with a status the declaration does not list");
        if (Subscription(read) is not { State: SubscriptionStates.Unknown } subscription ||
            subscription.RawStatus != undeclared)
        {
            Fail(ProviderRules.SubscriptionState,
                $"{ReadWebhook} to read a subscription in the state Unknown with the raw status '{undeclared}' from a signed event with that status, which the declaration does not list",
                $"it read {ProviderDriver.Described(read)}");
        }

        return Task.CompletedTask;
    });

    /// <summary>
    /// FR-SU-03: <c>GetSubscriptionStateAsync</c> answers Canceled for a declared status whose neutral state is
    /// Canceled, and NotCanceled for every other declared status: only the provider's own word answers Canceled (core
    /// BR-13).
    /// </summary>
    [Fact]
    public Task OnlyADeclaredCanceledStatusIsAnsweredCanceled() => CheckAsync(async check =>
    {
        var kit = new ProviderDriver(check);
        foreach (var status in check.Capabilities.SubscriptionStatuses)
        {
            var expected = status.State == SubscriptionStates.Canceled
                ? SubscriptionCancellationStates.Canceled
                : SubscriptionCancellationStates.NotCanceled;
            var answer = await kit.RunAsync(ProviderOperations.GetSubscriptionState,
                StubAnswer.Status(status.RawStatus));
            if (answer is not { Outcome: BillingOutcomes.Ok, Value: SubscriptionCancellationStates state } ||
                state != expected)
            {
                Fail(ProviderRules.CanceledSubscription,
                    $"{ProviderOperations.GetSubscriptionState} to answer Ok with {expected} when the stub reports the declared status '{status.RawStatus}', which the declaration maps to {status.State}",
                    $"it answered {answer}");
            }
        }
    });

    /// <summary>
    /// FR-SU-04: <c>GetSubscriptionStateAsync</c> answers Unavailable for a status the declaration does not list: an
    /// undocumented status is never read as canceled, nor as not canceled (core BR-13).
    /// </summary>
    [Fact]
    public Task ReadingAnUndeclaredSubscriptionStatusIsUnavailable() => CheckAsync(async check =>
    {
        var kit = new ProviderDriver(check);
        var undeclared = kit.Next("status");
        var answer = await kit.RunAsync(ProviderOperations.GetSubscriptionState, StubAnswer.Status(undeclared));
        if (answer.Outcome != BillingOutcomes.Unavailable)
        {
            Fail(ProviderRules.CanceledSubscription,
                $"{ProviderOperations.GetSubscriptionState} to answer Unavailable when the stub reports the status '{undeclared}', which the declaration does not list",
                $"it answered {answer}");
        }
    });

    /// <summary>
    /// FR-SU-05: a subscription whose provider id is not in the plan map, read from a signed subscription event, is
    /// reported with no plan code, never a guessed one (core BR-21).
    /// </summary>
    [Fact]
    public Task AProviderIdOutsideThePlanMapIsReportedWithNoPlanCode() => CheckAsync(check =>
    {
        var kit = new ProviderDriver(check);
        var source = "a signed subscription event naming a provider id that is not in the plan map";
        var read = kit.ReadSigned(kit.SubscriptionEvent(Typical(kit, check)) with { PlanCode = null, Cycle = null },
            $"for {source}");
        if (Subscription(read) is not { PlanCode: null })
        {
            Fail(ProviderRules.UnmappedProviderId, $"{ReadWebhook} to report no plan code for {source}",
                Subscription(read) is { } subscription
                    ? $"it reported the plan code '{subscription.PlanCode}'"
                    : $"it read {ProviderDriver.Described(read)}");
        }

        return Task.CompletedTask;
    });

    /// <summary>
    /// FR-SU-06: a subscription scheduled to cancel at a given time, read from a signed subscription event, is reported
    /// with <c>CancelsAtPeriodEnd</c> set and <c>CancelsAt</c> equal to that time (core BR-12).
    /// </summary>
    [Fact]
    public Task AScheduledCancellationIsReportedWithItsTime() => CheckAsync(check =>
    {
        var kit = new ProviderDriver(check);
        var status = Typical(kit, check);
        var cancelsAt = kit.Now + CancelsIn;
        var source = $"a signed event of a subscription (the status '{status}') scheduled to cancel then";
        var read = kit.ReadSigned(kit.SubscriptionEvent(status) with { CancelsAt = cancelsAt }, $"for {source}");
        if (Subscription(read) is not { CancelsAtPeriodEnd: true } subscription || subscription.CancelsAt != cancelsAt)
        {
            Fail(ProviderRules.ScheduledCancellation,
                $"{ReadWebhook} to report CancelsAtPeriodEnd true and CancelsAt {cancelsAt:O} for {source}",
                Subscription(read) is { } reported
                    ? $"it reported CancelsAtPeriodEnd {(reported.CancelsAtPeriodEnd ? "true" : "false")} and " +
                      (reported.CancelsAt is { } time ? $"CancelsAt {time:O}" : "no CancelsAt")
                    : $"it read {ProviderDriver.Described(read)}");
        }

        return Task.CompletedTask;
    });

    /// <summary>
    /// FR-SU-07: <c>ChangePlanAsync</c> to a plan code that is not in the plan map is Rejected with
    /// <c>billing.unknown_plan</c>, with no call reaching the stub (core BR-20 and BR-29).
    /// </summary>
    [Fact]
    public Task APlanChangeToAnUnmappedPlanCodeIsRejectedBeforeAnyStubCall() => CheckAsync(check =>
    {
        var kit = new ProviderDriver(check);
        var unmapped = kit.Next("plan");
        return RefusedBeforeAnyStubCallAsync(kit, ProviderRules.PlanMap, ProviderOperations.ChangePlan,
            "a plan code that is not in the plan map", BillingErrorCodes.UnknownPlan,
            circumstance => kit.ChangePlanAsync(unmapped, check.Catalog.PlanCycles[0], circumstance));
    });

    /// <summary>
    /// FR-SU-08: <c>ChangeQuantityAsync</c> to a quantity of zero, one less than the contract allows, is Rejected with
    /// <c>billing.quantity_invalid</c>, with no call reaching the stub (core BR-17 and BR-29).
    /// </summary>
    [Fact]
    public Task AQuantityChangeBelowOneIsRejectedBeforeAnyStubCall() => CheckAsync(check =>
    {
        var kit = new ProviderDriver(check);
        return RefusedBeforeAnyStubCallAsync(kit, ProviderRules.Quantity, ProviderOperations.ChangeQuantity,
            "a quantity of 0", BillingErrorCodes.QuantityInvalid,
            circumstance => kit.ChangeQuantityAsync(0, circumstance));
    });

    /// <summary>
    /// FR-SU-09: <c>CancelSubscriptionAsync</c> answers Ok, with true, when the stub accepts the cancellation (core
    /// BR-49).
    /// </summary>
    [Fact]
    public Task CancelingASubscriptionAnswersOkWhenTheStubAccepts() => CheckAsync(async check =>
    {
        var kit = new ProviderDriver(check);
        var answer = await kit.RunAsync(ProviderOperations.CancelSubscription, StubAnswer.Ok());
        if (answer is not { Outcome: BillingOutcomes.Ok, Value: true })
        {
            Fail(ProviderRules.SubscriptionCancellation,
                $"{ProviderOperations.CancelSubscription} to answer Ok with true when the stub accepts the cancellation",
                $"it answered {answer}");
        }
    });

    /// <summary>
    /// FR-SU-10: <c>CancelSubscriptionAsync</c> asks the stub for a cancellation at once when called Immediately, and
    /// at the end of the period when called AtPeriodEnd, and answers Ok, with true, when the stub accepts either (core
    /// BR-49).
    /// </summary>
    [Fact]
    public Task ACancellationReachesTheStubWithTheTimingAsked() => CheckAsync(async check =>
    {
        var kit = new ProviderDriver(check);
        foreach (var timing in Enum.GetValues<SubscriptionCancellationTimings>())
        {
            check.Stub.Answer(ProviderOperations.CancelSubscription, StubAnswer.Ok());
            var mark = check.Stub.Calls.Count;
            var answer = await kit.CancelSubscriptionAsync(timing,
                $"when asked to cancel {timing} and the stub accepts the cancellation");
            var seen = kit.Since(mark)
                .Where(received => received.Operation == ProviderOperations.CancelSubscription).ToList();
            if (!seen.Any(received => received.CancellationTiming == timing))
            {
                Fail(ProviderRules.SubscriptionCancellation,
                    $"a cancellation asked {timing} to reach the stub as a {ProviderOperations.CancelSubscription} call with that timing",
                    seen.Count == 0
                        ? $"the stub received no {ProviderOperations.CancelSubscription} call, the provider having answered {answer}"
                        : $"the stub saw {string.Join(", ", seen.Select(received => received.CancellationTiming?.ToString() ?? "no timing"))}");
            }

            if (answer is not { Outcome: BillingOutcomes.Ok, Value: true })
            {
                Fail(ProviderRules.SubscriptionCancellation,
                    $"{ProviderOperations.CancelSubscription} asked {timing} to answer Ok with true when the stub accepts the cancellation",
                    $"it answered {answer}");
            }
        }
    });

    // A change the library refuses: Rejected with the library's code, and nothing sent to the stub, which the kit
    // therefore programs with no answer.
    private static async Task RefusedBeforeAnyStubCallAsync(ProviderDriver kit, string rule,
        ProviderOperations operation, string target, string code, Func<string, Task<ProviderAnswer>> ask)
    {
        var mark = kit.Stub.Calls.Count;
        var answer = await ask($"when asked to change to {target}");
        if (answer.Outcome != BillingOutcomes.Rejected || answer.ErrorCode != code)
        {
            Fail(rule, $"{operation} to {target} to be Rejected with {code}", $"it answered {answer}");
        }

        if (kit.Since(mark) is { Count: > 0 } calls)
        {
            Fail(rule, $"{operation} to {target} to reach no stub call",
                $"the stub received {string.Join(", ", calls.Select(call => call.Operation))}");
        }
    }

    // The status of an event whose check is not about the status: a declared one whose state is Active, else the first
    // that is not Canceled, else the first the declaration lists, else one of the kit's own.
    private static string Typical(ProviderDriver kit, CheckContext check) => check.Capabilities.SubscriptionStatuses
        .OrderBy(status => status.State switch
        {
            SubscriptionStates.Active => 0,
            SubscriptionStates.Canceled => 2,
            _ => 1
        })
        .Select(status => status.RawStatus)
        .FirstOrDefault() ?? kit.Next("status");

    private static ProviderSubscription? Subscription(WebhookReading reading) =>
        (reading as WebhookReading.Event)?.BillingEvent.Subscription;
}
