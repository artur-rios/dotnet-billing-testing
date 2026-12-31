using Xunit;

namespace ArturRios.Billing.Testing;

/// <summary>
/// The checkout suite for a provider package: a checkout opens in each declared style with what the style needs; the
/// library's own refusals (an undeclared style, an unknown coupon, plan or product code, an over-long reference, a
/// quantity below one, a malformed customer email) are answered before any call; a customer's email reaches the
/// provider's API; a checkout's status maps to its declared neutral state; and canceling a checkout ends as the
/// declaration says (core BR-04, BR-14, BR-15, BR-17 to BR-20, BR-29 and BR-48).
/// </summary>
/// <typeparam name="TFixture">The provider's fixture, created afresh for every check.</typeparam>
/// <remarks>
/// <para>
/// Derive it once per fixture in the provider's test project; xUnit runs every check. Every expectation that depends
/// on the provider is read from its capability declaration, never from the stub's answers. A check the declaration
/// makes moot passes without calling the provider, so a package's test run skips nothing: the hosted or the embedded
/// check for a style the declaration does not list, the undeclared-style check when it lists both, each of the two
/// open-checkout checks for the other answer to <see cref="ProviderCapabilities.CanCancelCheckout"/>, and a check
/// that needs an open, an expired or a paid checkout when the declaration lists no status with that neutral state.
/// </para>
/// <para>
/// A checkout is a subscription checkout for the catalog plan, monthly, for one seat, with a reference and an
/// idempotency key made for the call, in the first style the declaration lists unless the check is about a style. The
/// stub answers <see cref="ProviderOperations.CreateCheckout"/> with <see cref="StubAnswer.Ok"/> in the style the
/// request asks for, and records the email it was sent in <see cref="StubCall.CustomerEmail"/>.
/// </para>
/// <para>
/// The kit tells the stub what a checkout is with <see cref="StubAnswer.Status"/>, queued for
/// <see cref="ProviderOperations.GetCheckoutState"/> or <see cref="ProviderOperations.CancelCheckout"/>: the checkout
/// the operation's next call names has that status and, when the answer carries one, that expiry. For a cancel, the
/// stub answers every request the package makes to cancel that checkout (a read of it first, where the package makes
/// one), and lets an open one be canceled where its provider can. An open checkout is one in a declared status whose
/// state is Open; the kit says it expires 23 hours after the check's clock, and an expired one that it expired an
/// hour before.
/// </para>
/// <para>
/// A check fails under core BR-01, naming the operation, when a call throws, whatever else the check asserts, and
/// naming the catalog code when the provider says its settings do not map the catalog plan.
/// </para>
/// </remarks>
public abstract class CheckoutConformance<TFixture> : ConformanceSuite<TFixture>
    where TFixture : IBillingProviderFixture, new()
{
    private static readonly TimeSpan OpenFor = TimeSpan.FromHours(23);

    private static readonly TimeSpan ExpiredFor = TimeSpan.FromHours(1);

    /// <summary>
    /// FR-CK-01: a checkout in the hosted style, when the declaration lists it, answers Ok with a session carrying a
    /// <c>Url</c> (core BR-19).
    /// </summary>
    [Fact]
    public Task AHostedCheckoutReturnsASessionWithAUrl() => CheckAsync(async check =>
    {
        if (!check.Capabilities.Styles.Contains(CheckoutStyles.Hosted))
        {
            return;
        }

        var answer = await OpenInAsync(check, CheckoutStyles.Hosted);
        if (answer is not { Outcome: BillingOutcomes.Ok, Value: CheckoutSession { Url: not null } })
        {
            Fail(ProviderRules.CheckoutStyle,
                $"{ProviderOperations.CreateCheckout} in the declared Hosted style to answer Ok with a session carrying a Url when the stub answers Ok",
                answer.Value is CheckoutSession ? "it answered Ok with a session carrying no Url" : $"it answered {answer}");
        }
    });

    /// <summary>
    /// FR-CK-02: a checkout in the embedded style, when the declaration lists it, answers Ok with a session carrying a
    /// <c>Url</c> or a <c>ClientSecret</c> (core BR-19).
    /// </summary>
    [Fact]
    public Task AnEmbeddedCheckoutReturnsASessionWithAUrlOrAClientSecret() => CheckAsync(async check =>
    {
        if (!check.Capabilities.Styles.Contains(CheckoutStyles.Embedded))
        {
            return;
        }

        var answer = await OpenInAsync(check, CheckoutStyles.Embedded);
        if (answer is not { Outcome: BillingOutcomes.Ok, Value: CheckoutSession session } ||
            (session.Url is null && session.ClientSecret is null))
        {
            Fail(ProviderRules.CheckoutStyle,
                $"{ProviderOperations.CreateCheckout} in the declared Embedded style to answer Ok with a session carrying a Url or a client secret when the stub answers Ok",
                $"it answered {answer}");
        }
    });

    /// <summary>
    /// FR-CK-03: a checkout in a style the declaration does not list is Rejected with
    /// <c>billing.style_not_supported</c>, with no call reaching the stub (core BR-19).
    /// </summary>
    [Fact]
    public Task AnUndeclaredStyleIsRejectedBeforeAnyStubCall() => CheckAsync(async check =>
    {
        var kit = new ProviderDriver(check);
        foreach (var style in Enum.GetValues<CheckoutStyles>().Except(check.Capabilities.Styles))
        {
            await RefusedBeforeAnyStubCallAsync(kit, ProviderRules.CheckoutStyle, kit.Subscription(style),
                $"a checkout in the undeclared {style} style", BillingErrorCodes.StyleNotSupported);
        }
    });

    /// <summary>
    /// FR-CK-04: a checkout whose coupon code is not in the coupon map is Rejected with
    /// <c>billing.unknown_coupon</c>, with no call reaching the stub (core BR-18 and BR-29).
    /// </summary>
    [Fact]
    public Task AnUnknownCouponIsRejectedBeforeAnyStubCall() => CheckAsync(check =>
    {
        var kit = new ProviderDriver(check);
        return RefusedBeforeAnyStubCallAsync(kit, ProviderRules.Coupon,
            kit.Subscription() with { CouponCode = kit.Next("coupon") },
            "a checkout with a coupon code that is not in the coupon map", BillingErrorCodes.UnknownCoupon);
    });

    /// <summary>
    /// FR-CK-05: a checkout whose reference is of 201 characters, one more than the contract allows, is Rejected with
    /// <c>billing.reference_too_long</c>, with no call reaching the stub (core BR-04 and BR-29).
    /// </summary>
    [Fact]
    public Task AReferenceOver200CharactersIsRejectedBeforeAnyStubCall() => CheckAsync(check =>
    {
        var kit = new ProviderDriver(check);
        var tooLong = CheckoutRequestValidator.MaxReferenceLength + 1;
        return RefusedBeforeAnyStubCallAsync(kit, ProviderRules.Reference,
            kit.Subscription() with { Reference = kit.Next("reference").PadRight(tooLong, 'r') },
            $"a checkout with a reference of {tooLong} characters", BillingErrorCodes.ReferenceTooLong);
    });

    /// <summary>
    /// FR-CK-06: a checkout whose quantity is zero, one less than the contract allows, is Rejected with
    /// <c>billing.quantity_invalid</c>, with no call reaching the stub (core BR-17 and BR-29).
    /// </summary>
    [Fact]
    public Task AQuantityBelowOneIsRejectedBeforeAnyStubCall() => CheckAsync(check =>
    {
        var kit = new ProviderDriver(check);
        return RefusedBeforeAnyStubCallAsync(kit, ProviderRules.Quantity, kit.Subscription() with { Quantity = 0 },
            "a checkout with a quantity of 0", BillingErrorCodes.QuantityInvalid);
    });

    /// <summary>
    /// FR-CK-07: a subscription checkout whose plan code is not in the plan map is Rejected with
    /// <c>billing.unknown_plan</c>, and a purchase checkout whose product code is not in it with
    /// <c>billing.unknown_product</c>, with no call reaching the stub (core BR-20 and BR-29).
    /// </summary>
    [Fact]
    public Task UnmappedPlanAndProductCodesAreRejectedBeforeAnyStubCall() => CheckAsync(async check =>
    {
        var kit = new ProviderDriver(check);
        await RefusedBeforeAnyStubCallAsync(kit, ProviderRules.PlanMap,
            kit.Subscription() with { Code = kit.Next("plan") },
            "a subscription checkout for a plan code that is not in the plan map", BillingErrorCodes.UnknownPlan);
        await RefusedBeforeAnyStubCallAsync(kit, ProviderRules.PlanMap,
            CheckoutRequest.ForPurchase(kit.Next("product"), kit.Next("reference"), kit.Style),
            "a purchase checkout for a product code that is not in the plan map", BillingErrorCodes.UnknownProduct);
    });

    /// <summary>
    /// FR-CK-08: every checkout status the declaration lists, read through <c>GetCheckoutStateAsync</c>, answers Ok
    /// with its declared neutral state and the raw status exactly as the stub reported it (core BR-15).
    /// </summary>
    [Fact]
    public Task EveryDeclaredCheckoutStatusMapsToItsDeclaredState() => CheckAsync(async check =>
    {
        var kit = new ProviderDriver(check);
        foreach (var status in check.Capabilities.CheckoutStatuses)
        {
            var answer = await kit.RunAsync(ProviderOperations.GetCheckoutState, StubAnswer.Status(status.RawStatus));
            if (answer is not { Outcome: BillingOutcomes.Ok, Value: CheckoutStatus read } ||
                read.State != status.State || read.RawStatus != status.RawStatus)
            {
                Fail(ProviderRules.CheckoutState,
                    $"{ProviderOperations.GetCheckoutState} to answer Ok with {status.State} and the raw status '{status.RawStatus}' when the stub reports the declared status '{status.RawStatus}'",
                    $"it answered {Read(answer)}");
            }
        }
    });

    /// <summary>
    /// FR-CK-09: a checkout status the declaration does not list, read through <c>GetCheckoutStateAsync</c>, answers
    /// Unavailable, never a guess (core BR-15).
    /// </summary>
    [Fact]
    public Task AnUndeclaredCheckoutStatusIsUnavailable() => CheckAsync(async check =>
    {
        var kit = new ProviderDriver(check);
        var undeclared = kit.Next("status");
        var answer = await kit.RunAsync(ProviderOperations.GetCheckoutState, StubAnswer.Status(undeclared));
        if (answer.Outcome != BillingOutcomes.Unavailable)
        {
            Fail(ProviderRules.CheckoutState,
                $"{ProviderOperations.GetCheckoutState} to answer Unavailable when the stub reports the status '{undeclared}', which the declaration does not list",
                $"it answered {Read(answer)}");
        }
    });

    /// <summary>
    /// FR-CK-10: a provider declared able to cancel a checkout answers Canceled when an open checkout is canceled, for
    /// every declared status whose state is Open (core BR-14).
    /// </summary>
    [Fact]
    public Task AnOpenCheckoutIsCanceledByAProviderDeclaredAbleToCancel() => CheckAsync(async check =>
    {
        if (!check.Capabilities.CanCancelCheckout)
        {
            return;
        }

        var kit = new ProviderDriver(check);
        var expiry = check.Clock.GetUtcNow() + OpenFor;
        foreach (var status in Declared(check, CheckoutStates.Open))
        {
            var answer = await kit.RunAsync(ProviderOperations.CancelCheckout, StubAnswer.Status(status, expiry));
            if (!Ended(answer, CheckoutCancellationStates.Canceled, null))
            {
                Fail(ProviderRules.CheckoutCancellation,
                    $"{ProviderOperations.CancelCheckout} to answer Ok with Canceled when the stub reports an open checkout (the status '{status}'), since the declaration says the provider can cancel a checkout",
                    $"it answered {Canceling(answer)}");
            }
        }
    });

    /// <summary>
    /// FR-CK-11: a provider declared unable to cancel a checkout answers NotCancelable, with the expiry the stub
    /// reports, when an open checkout is canceled, for every declared status whose state is Open (core BR-14).
    /// </summary>
    [Fact]
    public Task AnOpenCheckoutIsNotCancelableUntilItsExpiryForAProviderDeclaredUnableToCancel() =>
        CheckAsync(async check =>
        {
            if (check.Capabilities.CanCancelCheckout)
            {
                return;
            }

            var kit = new ProviderDriver(check);
            var expiry = check.Clock.GetUtcNow() + OpenFor;
            foreach (var status in Declared(check, CheckoutStates.Open))
            {
                var answer = await kit.RunAsync(ProviderOperations.CancelCheckout, StubAnswer.Status(status, expiry));
                if (!Ended(answer, CheckoutCancellationStates.NotCancelable, expiry))
                {
                    Fail(ProviderRules.CheckoutCancellation,
                        $"{ProviderOperations.CancelCheckout} to answer Ok with NotCancelable until {expiry:O} when the stub reports an open checkout (the status '{status}') that expires then, since the declaration says the provider cannot cancel a checkout",
                        $"it answered {Canceling(answer)}");
                }
            }
        });

    /// <summary>
    /// FR-CK-12: canceling an expired checkout answers AlreadyExpired, for every declared status whose state is
    /// Expired, whether or not the provider can cancel a checkout (core BR-14).
    /// </summary>
    [Fact]
    public Task CancelingAnExpiredCheckoutAnswersAlreadyExpired() => CheckAsync(async check =>
    {
        var kit = new ProviderDriver(check);
        var expiry = check.Clock.GetUtcNow() - ExpiredFor;
        foreach (var status in Declared(check, CheckoutStates.Expired))
        {
            var answer = await kit.RunAsync(ProviderOperations.CancelCheckout, StubAnswer.Status(status, expiry));
            if (!Ended(answer, CheckoutCancellationStates.AlreadyExpired, null))
            {
                Fail(ProviderRules.CheckoutCancellation,
                    $"{ProviderOperations.CancelCheckout} to answer Ok with AlreadyExpired when the stub reports an expired checkout (the status '{status}')",
                    $"it answered {Canceling(answer)}");
            }
        }
    });

    /// <summary>
    /// FR-CK-13: canceling a paid checkout answers AlreadyPaid, for every declared status whose state is Paid, whether
    /// or not the provider can cancel a checkout (core BR-14).
    /// </summary>
    [Fact]
    public Task CancelingAPaidCheckoutAnswersAlreadyPaid() => CheckAsync(async check =>
    {
        var kit = new ProviderDriver(check);
        foreach (var status in Declared(check, CheckoutStates.Paid))
        {
            var answer = await kit.RunAsync(ProviderOperations.CancelCheckout, StubAnswer.Status(status));
            if (!Ended(answer, CheckoutCancellationStates.AlreadyPaid, null))
            {
                Fail(ProviderRules.CheckoutCancellation,
                    $"{ProviderOperations.CancelCheckout} to answer Ok with AlreadyPaid when the stub reports a paid checkout (the status '{status}')",
                    $"it answered {Canceling(answer)}");
            }
        }
    });

    /// <summary>
    /// FR-CK-14: a checkout whose customer email is malformed (it has no <c>@</c>) is Rejected with
    /// <c>billing.email_invalid</c>, with no call reaching the stub (core BR-48).
    /// </summary>
    [Fact]
    public Task AMalformedCustomerEmailIsRejectedBeforeAnyStubCall() => CheckAsync(check =>
    {
        var kit = new ProviderDriver(check);
        return RefusedBeforeAnyStubCallAsync(kit, ProviderRules.CustomerEmail,
            kit.Subscription() with { CustomerEmail = kit.Next("email") },
            "a checkout with a malformed customer email", BillingErrorCodes.EmailInvalid);
    });

    /// <summary>
    /// FR-CK-15: a checkout with a well-formed customer email and no customer id passes that email, unchanged, to the
    /// stub's <see cref="ProviderOperations.CreateCheckout"/> call (core BR-48).
    /// </summary>
    [Fact]
    public Task ACustomerEmailWithNoCustomerIdReachesTheStub() => CheckAsync(async check =>
    {
        var kit = new ProviderDriver(check);
        var email = $"{kit.Next("customer")}@kit.example";
        check.Stub.Answer(ProviderOperations.CreateCheckout, StubAnswer.Ok());
        var mark = check.Stub.Calls.Count;
        var answer = await kit.OpenAsync(kit.Subscription() with { CustomerEmail = email },
            "with a customer email and no customer id when the stub answers Ok");
        var seen = kit.Since(mark).Where(received => received.Operation == ProviderOperations.CreateCheckout).ToList();
        if (!seen.Any(received => received.CustomerEmail == email))
        {
            // An email is never quoted in a failure, not even one the kit made.
            Fail(ProviderRules.CustomerEmail,
                $"the customer email of a checkout with no customer id to reach the stub with {ProviderOperations.CreateCheckout}",
                seen.Count == 0
                    ? $"the stub received no {ProviderOperations.CreateCheckout} call, the provider having answered {answer}"
                    : seen.Any(received => received.CustomerEmail is not null)
                        ? "the stub saw another email"
                        : "the stub saw no customer email");
        }
    });

    private static Task<ProviderAnswer> OpenInAsync(CheckContext check, CheckoutStyles style)
    {
        var kit = new ProviderDriver(check);
        check.Stub.Answer(ProviderOperations.CreateCheckout, StubAnswer.Ok());
        return kit.OpenAsync(kit.Subscription(style), $"in the {style} style when the stub answers Ok");
    }

    // A request the library refuses: Rejected with the library's code, and nothing sent to the stub, which the kit
    // therefore programs with no answer.
    private static async Task RefusedBeforeAnyStubCallAsync(ProviderDriver kit, string rule, CheckoutRequest request,
        string description, string code)
    {
        var mark = kit.Stub.Calls.Count;
        var answer = await kit.OpenAsync(request, $"when asked for {description}");
        if (answer.Outcome != BillingOutcomes.Rejected || answer.ErrorCode != code)
        {
            Fail(rule, $"{ProviderOperations.CreateCheckout} for {description} to be Rejected with {code}",
                $"it answered {answer}");
        }

        if (kit.Since(mark) is { Count: > 0 } calls)
        {
            Fail(rule, $"{ProviderOperations.CreateCheckout} for {description} to reach no stub call",
                $"the stub received {string.Join(", ", calls.Select(call => call.Operation))}");
        }
    }

    // The raw statuses the declaration lists for a neutral state: none makes the check that needs one moot.
    private static IEnumerable<string> Declared(CheckContext check, CheckoutStates state) =>
        check.Capabilities.CheckoutStatuses.Where(status => status.State == state).Select(status => status.RawStatus);

    private static bool Ended(ProviderAnswer answer, CheckoutCancellationStates state, DateTimeOffset? expiresAt) =>
        answer is { Outcome: BillingOutcomes.Ok, Value: CheckoutCancellation cancellation } &&
        cancellation.State == state && cancellation.ExpiresAt == expiresAt;

    // A status and a cancellation are reported in full: a state, a provider's status and a time are not secrets.
    private static string Read(ProviderAnswer answer) =>
        answer is { Outcome: BillingOutcomes.Ok, Value: CheckoutStatus status }
            ? $"Ok with {status.State} and the raw status '{status.RawStatus}'"
            : answer.ToString();

    private static string Canceling(ProviderAnswer answer) =>
        answer is { Outcome: BillingOutcomes.Ok, Value: CheckoutCancellation cancellation }
            ? $"Ok with {cancellation.State}" +
              (cancellation.ExpiresAt is { } expiresAt ? $" until {expiresAt:O}" : "")
            : answer.ToString();
}
