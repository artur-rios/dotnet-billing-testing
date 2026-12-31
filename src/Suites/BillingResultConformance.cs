using Xunit;

namespace ArturRios.Billing.Testing;

/// <summary>
/// The result suite for a provider package: every operation answers Ok, Rejected or Unavailable exactly as the
/// contract says, and never throws, whatever its stub answers; and a creating or changing operation refuses a missing
/// or over-long idempotency key before any call, and sends a valid one unchanged (core BR-01 to BR-03, BR-13 and
/// BR-47).
/// </summary>
/// <typeparam name="TFixture">The provider's fixture, created afresh for every check.</typeparam>
/// <remarks>
/// <para>
/// Derive it once per fixture in the provider's test project; xUnit runs every check. A check the declaration makes
/// moot (the key reaching the stub, for a provider declared to take no idempotency key) passes without calling the
/// provider, so a package's test run skips nothing.
/// </para>
/// <para>
/// The kit programs the stub just before each call it makes, with the neutral answers of <see cref="StubAnswer"/>, and
/// calls each operation with checkout, subscription and customer ids, keys and references made for the check alone:
/// the stub answers the next call of an operation whatever id it names. A checkout is a subscription checkout for the
/// catalog plan, monthly, in the first style the declaration lists. A check fails under core BR-01, naming the
/// operation, when a call throws, whatever else the check asserts.
/// </para>
/// </remarks>
public abstract class BillingResultConformance<TFixture> : ConformanceSuite<TFixture>
    where TFixture : IBillingProviderFixture, new()
{
    /// <summary>
    /// FR-RS-01: every operation answers Ok with its value when the stub answers Ok: a checkout session, a checkout
    /// status, a checkout cancellation, true for a change of plan, a change of quantity and a subscription
    /// cancellation, Canceled or NotCanceled, a portal address, and the prices (core BR-01).
    /// </summary>
    [Fact]
    public Task EveryOperationAnswersOkWithItsValue() => CheckAsync(async check =>
    {
        var kit = new ProviderDriver(check);
        foreach (var operation in ProviderDriver.Operations)
        {
            var answer = await kit.RunAsync(operation, StubAnswer.Ok());
            var (fits, expected) = OkValue(operation, answer);
            if (answer.Outcome != BillingOutcomes.Ok || !fits)
            {
                Fail(ProviderRules.Result, $"{operation} to answer Ok with {expected} when the stub answers Ok",
                    $"it answered {answer}");
            }
        }
    });

    /// <summary>
    /// FR-RS-02: every operation but the read of a subscription's cancellation answers Rejected, carrying the stub's
    /// error code, when the stub answers a client error with that code (core BR-02).
    /// </summary>
    [Fact]
    public Task ClientErrorIsRejectedWithTheStubsCode() => CheckAsync(async check =>
    {
        var kit = new ProviderDriver(check);
        var code = kit.ErrorCode;
        foreach (var operation in ProviderDriver.Operations.Where(operation =>
                     operation != ProviderOperations.GetSubscriptionState))
        {
            var answer = await kit.RunAsync(operation, StubAnswer.ClientError(code));
            if (answer.Outcome != BillingOutcomes.Rejected || answer.ErrorCode != code)
            {
                Fail(ProviderRules.Rejected,
                    $"{operation} to answer Rejected with {code} when the stub answers a client error with it",
                    $"it answered {answer}");
            }
        }
    });

    /// <summary>
    /// FR-RS-02: <c>GetSubscriptionStateAsync</c> answers Unavailable when the stub answers a client error: a
    /// subscription that cannot be read is never reported as refused or canceled (core BR-13).
    /// </summary>
    [Fact]
    public Task AClientErrorReadingASubscriptionIsUnavailable() => CheckAsync(async check =>
    {
        var kit = new ProviderDriver(check);
        var stubAnswer = StubAnswer.ClientError(kit.ErrorCode);
        var answer = await kit.RunAsync(ProviderOperations.GetSubscriptionState, stubAnswer);
        if (answer.Outcome != BillingOutcomes.Unavailable)
        {
            Fail(ProviderRules.UnreadableSubscription,
                $"{ProviderOperations.GetSubscriptionState} to answer Unavailable when the stub {ProviderDriver.Described(stubAnswer)}, since a subscription that cannot be read is never reported as refused or canceled",
                $"it answered {answer}");
        }
    });

    /// <summary>FR-RS-03: every operation answers Unavailable when the stub answers a server error (core BR-03).</summary>
    [Fact]
    public Task ServerErrorIsUnavailable() => FailureIsUnavailableAsync(StubAnswer.ServerError());

    /// <summary>FR-RS-04: every operation answers Unavailable when the stub times out (core BR-03).</summary>
    [Fact]
    public Task TimeoutIsUnavailable() => FailureIsUnavailableAsync(StubAnswer.Timeout());

    /// <summary>FR-RS-05: every operation answers Unavailable when the stub fails at the network (core BR-03).</summary>
    [Fact]
    public Task NetworkFailureIsUnavailable() => FailureIsUnavailableAsync(StubAnswer.NetworkFailure());

    /// <summary>
    /// FR-RS-06: every operation answers Unavailable when the stub's answer is not what was asked (core BR-03).
    /// </summary>
    [Fact]
    public Task AnAnswerThatIsNotWhatWasAskedIsUnavailable() => FailureIsUnavailableAsync(StubAnswer.NotWhatWasAsked());

    /// <summary>
    /// FR-RS-07: no operation throws, whether the stub answers Ok, a client error, a server error, a timeout, a network
    /// failure or something that is not what was asked (core BR-01).
    /// </summary>
    [Fact]
    public Task NoOperationThrowsForAnyStubAnswer() => CheckAsync(async check =>
    {
        var kit = new ProviderDriver(check);
        StubAnswer[] answers =
        [
            StubAnswer.Ok(), StubAnswer.ClientError(kit.ErrorCode), StubAnswer.ServerError(), StubAnswer.Timeout(),
            StubAnswer.NetworkFailure(), StubAnswer.NotWhatWasAsked()
        ];
        foreach (var operation in ProviderDriver.Operations)
        {
            foreach (var answer in answers)
            {
                await kit.RunAsync(operation, answer);
            }
        }
    });

    /// <summary>
    /// FR-RS-08: every creating or changing operation answers Rejected with <c>billing.idempotency_key_missing</c> for
    /// an empty key and <c>billing.idempotency_key_too_long</c> for one of 256 characters, with no call reaching the
    /// stub (core BR-47).
    /// </summary>
    [Fact]
    public Task MissingAndOverLongIdempotencyKeysAreRejectedBeforeAnyStubCall() => CheckAsync(async check =>
    {
        var kit = new ProviderDriver(check);
        var tooLong = IdempotencyKeys.MaxLength + 1;
        (string Key, string Description, string Code)[] keys =
        [
            ("", "an empty idempotency key", BillingErrorCodes.IdempotencyKeyMissing),
            (kit.Next("key").PadRight(tooLong, 'k'), $"an idempotency key of {tooLong} characters",
                BillingErrorCodes.IdempotencyKeyTooLong)
        ];
        foreach (var operation in ProviderDriver.KeyedOperations)
        {
            foreach (var (key, description, code) in keys)
            {
                var mark = check.Stub.Calls.Count;
                var answer = await kit.CallAsync(operation, key, $"when called with {description}");
                if (answer.Outcome != BillingOutcomes.Rejected || answer.ErrorCode != code)
                {
                    Fail(ProviderRules.IdempotencyKey, $"{operation} with {description} to be Rejected with {code}",
                        $"it answered {answer}");
                }

                if (kit.Since(mark) is { Count: > 0 } calls)
                {
                    Fail(ProviderRules.IdempotencyKey, $"{operation} with {description} to reach no stub call",
                        $"the stub received {string.Join(", ", calls.Select(call => call.Operation))}");
                }
            }
        }
    });

    /// <summary>
    /// FR-RS-09: a provider declared to take idempotency keys sends each creating or changing operation's key unchanged
    /// to the stub (core BR-47). Canceling a checkout is left out for a provider declared unable to cancel one: it
    /// makes no canceling call to carry the key.
    /// </summary>
    [Fact]
    public Task IdempotencyKeysReachTheStubUnchanged() => CheckAsync(async check =>
    {
        if (!check.Capabilities.TakesIdempotencyKeys)
        {
            return;
        }

        var kit = new ProviderDriver(check);
        foreach (var operation in ProviderDriver.KeyedOperations.Where(operation =>
                     operation != ProviderOperations.CancelCheckout || check.Capabilities.CanCancelCheckout))
        {
            var key = kit.Next("key");
            check.Stub.Answer(operation, StubAnswer.Ok());
            var mark = check.Stub.Calls.Count;
            await kit.CallAsync(operation, key, "when the stub answers Ok");
            var seen = kit.Since(mark).Where(received => received.Operation == operation).ToList();
            if (!seen.Any(received => received.IdempotencyKey == key))
            {
                Fail(ProviderRules.IdempotencyKey, $"{operation}'s idempotency key {key} to reach the stub unchanged",
                    seen.Count == 0
                        ? $"the stub received no {operation} call"
                        : $"the stub saw {string.Join(", ", seen.Select(received => received.IdempotencyKey ?? "no key"))}");
            }
        }
    });

    private Task FailureIsUnavailableAsync(StubAnswer stubAnswer) => CheckAsync(async check =>
    {
        var kit = new ProviderDriver(check);
        foreach (var operation in ProviderDriver.Operations)
        {
            var answer = await kit.RunAsync(operation, stubAnswer);
            if (answer.Outcome != BillingOutcomes.Unavailable)
            {
                Fail(ProviderRules.Unavailable,
                    $"{operation} to answer Unavailable when the stub {ProviderDriver.Described(stubAnswer)}",
                    $"it answered {answer}");
            }
        }
    });

    private static (bool Fits, string Expected) OkValue(ProviderOperations operation, ProviderAnswer answer) =>
        operation switch
        {
            ProviderOperations.CreateCheckout => (answer.Value is CheckoutSession, "a checkout session"),
            ProviderOperations.GetCheckoutState => (answer.Value is CheckoutStatus, "the checkout's status"),
            ProviderOperations.CancelCheckout => (answer.Value is CheckoutCancellation, "the checkout's cancellation"),
            ProviderOperations.GetSubscriptionState => (
                answer.Value is SubscriptionCancellationStates state && Enum.IsDefined(state),
                "Canceled or NotCanceled"),
            ProviderOperations.CreatePortalSession => (answer.Value is Uri, "the portal's address"),
            ProviderOperations.GetPrices => (answer.Value is IReadOnlyList<Price>, "the prices"),
            _ => (answer.Value is true, "true")
        };
}
