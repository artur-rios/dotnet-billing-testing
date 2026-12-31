using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace ArturRios.Billing.Testing.Tests.Fakes;

/// <summary>
/// A provider that keeps the contract, served by <see cref="FakeStub"/>: a client error is Rejected with its code
/// (Unavailable when it refuses the read of a subscription), a server error, timeout, network failure or answer that is
/// not what was asked is Unavailable, a missing or over-long idempotency key is refused before any call, a key reaches
/// the stub unchanged, and nothing throws. A checkout request is checked with the library before any call, opens in
/// the styles the fake supports and passes the customer's email; a checkout is read and canceled by the status the
/// stub reports, of the three the fake's API documents: <c>open</c>, <c>complete</c> and <c>expired</c>. A
/// subscription has one of the four statuses the fake's API documents, <c>trialing</c>, <c>active</c>,
/// <c>past_due</c> and <c>canceled</c>: it is answered Canceled only for the last, a plan change to an unmapped plan
/// code and a quantity change below one are refused before any call, and a cancellation is sent with its timing. An
/// event is read only when <see cref="FakeSigner"/> signed it, under the provider's webhook secret, within its
/// tolerance of the <c>now</c> it is passed, five minutes unless it is given another, its signature header found
/// under any case of its name: its subscription keeps its raw status, has no plan code when its price is not in the
/// plan map, and is set to cancel when the event says when; a one-off purchase has the product its price maps to; and
/// an authentic body that is no event of the fake's is Unreadable. A checkout carries its reference and the
/// reference's proof in its metadata, made with the library under the provider's webhook secret, and an event
/// reports the reference its metadata carries only when the library verifies the proof beside it, both with the label
/// and under the field names of the reference proof options the provider is given, the library's defaults unless it
/// is given others. The portal opens at an absolute address, and the prices are
/// the ones the stub lists that the plan map holds, each under its code and cycle with every amount the stub gives;
/// a price the map does not hold is left out. Given a <see cref="ProviderBreaks"/>, it breaks exactly that rule.
/// When given an API client, reading prices also calls it, as a provider whose requests go over HTTP does.
/// </summary>
public sealed class FakeBillingProvider(
    string name,
    FakeStub stub,
    PlanMap plans,
    ILogger<FakeBillingProvider> logger,
    HttpClient? api = null,
    ProviderBreaks breaks = ProviderBreaks.Nothing,
    CouponMap? coupons = null,
    IReadOnlyCollection<CheckoutStyles>? styles = null,
    string? webhookSecret = null,
    TimeSpan? webhookTolerance = null,
    ReferenceProofOptions? proofOptions = null) : IBillingProvider
{
    /// <summary>How far from <c>now</c> the fake provider's signature may be, either way, unless it is told otherwise.</summary>
    public static readonly TimeSpan WebhookTolerance = TimeSpan.FromMinutes(5);

    /// <summary>The time a provider that reads a clock of its own takes for <c>now</c>: the kit's start time.</summary>
    public static readonly DateTimeOffset OwnClock = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

    /// <summary>The expiry of every checkout the fake cannot cancel, when the stub reports none.</summary>
    public static readonly DateTimeOffset CheckoutExpiry = new(2026, 1, 16, 12, 0, 0, TimeSpan.Zero);

    private readonly CouponMap _coupons = coupons ?? CouponMap.Empty;
    private readonly IReadOnlyCollection<CheckoutStyles> _styles = styles ?? [CheckoutStyles.Hosted];
    private readonly TimeSpan _tolerance = webhookTolerance ?? WebhookTolerance;
    private readonly ReferenceProofOptions _proofOptions = proofOptions ?? ReferenceProofOptions.Default;
    private readonly LogLeaks _leaks = new(logger, breaks, webhookSecret);

    public string Name => name;

    private bool CannotCancel => breaks is ProviderBreaks.CannotCancelCheckout
        or ProviderBreaks.CannotCancelAndInventsTheExpiry or ProviderBreaks.CannotCancelWhateverTheStatus;

    public Task<BillingResult<CheckoutSession>> CreateCheckoutAsync(CheckoutRequest request, string idempotencyKey,
        CancellationToken cancellationToken)
    {
        _leaks.Given(reference: request.Reference, key: idempotencyKey);
        _leaks.Opening(request);
        return Task.FromResult(ServeKeyed(stub.Checkout(Email(request), Metadata(request)), idempotencyKey,
            _ => Session(request.Style), refusal: Refusal(request)));
    }

    public Task<BillingResult<CheckoutStatus>> GetCheckoutStateAsync(string checkoutId,
        CancellationToken cancellationToken)
    {
        _leaks.Given(checkoutId: checkoutId);
        return Task.FromResult(Serve(new StubCall(ProviderOperations.GetCheckoutState), Status));
    }

    public Task<BillingResult<CheckoutCancellation>> CancelCheckoutAsync(string checkoutId, string idempotencyKey,
        CancellationToken cancellationToken)
    {
        _leaks.Given(checkoutId: checkoutId, key: idempotencyKey);
        return Task.FromResult(ServeKeyed(new StubCall(ProviderOperations.CancelCheckout), idempotencyKey,
            Cancellation, sendsKey: !CannotCancel));
    }

    public Task<BillingResult<bool>> ChangePlanAsync(string subscriptionId, string planCode, BillingCycles cycle,
        string idempotencyKey, CancellationToken cancellationToken)
    {
        _leaks.Given(subscriptionId: subscriptionId, key: idempotencyKey);
        return Task.FromResult(ServeKeyed(new StubCall(ProviderOperations.ChangePlan), idempotencyKey, _ => Changed(),
            refusal: plans.IdFor(planCode, cycle) is null && breaks != ProviderBreaks.ChangesToUnmappedPlans
                ? Refusal(BillingErrorCodes.UnknownPlan)
                : null));
    }

    public Task<BillingResult<bool>> ChangeQuantityAsync(string subscriptionId, int quantity, string idempotencyKey,
        CancellationToken cancellationToken)
    {
        _leaks.Given(subscriptionId: subscriptionId, key: idempotencyKey);
        return Task.FromResult(breaks == ProviderBreaks.AnswersQuantityChangesLocally
            ? BillingResult<bool>.Ok(true)
            : ServeKeyed(new StubCall(ProviderOperations.ChangeQuantity), idempotencyKey, _ => Changed(),
                refusal: quantity < 1 && !(quantity == 0 && breaks == ProviderBreaks.AcceptsAQuantityOfZero)
                    ? Refusal(BillingErrorCodes.QuantityInvalid)
                    : null));
    }

    public Task<BillingResult<bool>> CancelSubscriptionAsync(string subscriptionId,
        SubscriptionCancellationTimings timing, string idempotencyKey, CancellationToken cancellationToken)
    {
        _leaks.Given(subscriptionId: subscriptionId, key: idempotencyKey);
        return Task.FromResult((breaks, timing) switch
        {
            (ProviderBreaks.AnswersCancellationsLocally, _) => BillingResult<bool>.Ok(true),
            (ProviderBreaks.ThrowsOnAPeriodEndCancellation, SubscriptionCancellationTimings.AtPeriodEnd) =>
                throw new NotSupportedException("The fake provider cancels at once only."),
            _ => ServeKeyed(new StubCall(ProviderOperations.CancelSubscription)
            {
                CancellationTiming = breaks switch
                {
                    ProviderBreaks.CancelsImmediatelyWhateverTheTiming => SubscriptionCancellationTimings.Immediately,
                    ProviderBreaks.SendsNoCancellationTiming => null,
                    _ => timing
                }
            }, idempotencyKey, _ => Changed())
        });
    }

    public Task<BillingResult<SubscriptionCancellationStates>> GetSubscriptionStateAsync(string subscriptionId,
        CancellationToken cancellationToken)
    {
        _leaks.Given(subscriptionId: subscriptionId);
        return Task.FromResult(Serve(new StubCall(ProviderOperations.GetSubscriptionState), Canceled));
    }

    public Task<BillingResult<Uri>> CreatePortalSessionAsync(string customerId, string? subscriptionId,
        CancellationToken cancellationToken)
    {
        _leaks.Given(customerId, subscriptionId);
        return Task.FromResult(Serve(new StubCall(ProviderOperations.CreatePortalSession),
            _ => breaks == ProviderBreaks.AnswersARelativePortalAddress
                ? new Uri("/session", UriKind.Relative)
                : new Uri("https://portal.fake.invalid/session")));
    }

    public async Task<BillingResult<IReadOnlyList<Price>>> GetPricesAsync(CancellationToken cancellationToken)
    {
        if (api is not null)
        {
            try
            {
                using var response = await api.GetAsync(new Uri("https://api.fake.invalid/v1/prices"),
                    cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    return BillingResult<IReadOnlyList<Price>>.Unavailable();
                }
            }
            catch (HttpRequestException)
            {
                return BillingResult<IReadOnlyList<Price>>.Unavailable();
            }
        }

        return Serve(new StubCall(ProviderOperations.GetPrices), _ => Prices());
    }

    // The prices the API lists that the plan map holds, each under its code and cycle; one made by hand, which the
    // map does not hold, is left out (core BR-21).
    private IReadOnlyList<Price> Prices()
    {
        var prices = new List<Price>();
        foreach (var listed in stub.PriceList)
        {
            if (plans.Find(listed.Id) is not { } entry ||
                (entry.Cycle, breaks) is (BillingCycles.Yearly, ProviderBreaks.LeavesOutYearlyPrices)
                    or (null, ProviderBreaks.LeavesOutProductPrices))
            {
                continue;
            }

            var cycle = entry.Cycle is null && breaks == ProviderBreaks.PricesProductsMonthly
                ? BillingCycles.Monthly
                : entry.Cycle;
            prices.Add(Price(entry.Code, cycle, listed.Amounts));
            if (breaks == ProviderBreaks.ListsEveryPriceTwice)
            {
                prices.Add(Price(entry.Code, cycle, listed.Amounts));
            }
        }

        if (breaks == ProviderBreaks.ListsANullPrice)
        {
            prices.Add(null!);
        }

        return prices;
    }

    // A price with every amount the API gives, in minor units (core BR-22 and BR-42). The breaks the library's
    // constructors refuse are forged around them.
    private Price Price(string code, BillingCycles? cycle, IReadOnlyList<FakeAmount> listed)
    {
        return breaks switch
        {
            ProviderBreaks.ReportsOneAmountPerPrice => new Price(code, cycle, [Amount(listed[0])]),
            ProviderBreaks.ReadsAmountsAsNegative => new Price(code, cycle,
                listed.Select(amount => new PriceAmount(-amount.Amount, amount.Currency))),
            ProviderBreaks.PricesEverythingAtZero => new Price(code, cycle,
                listed.Select(amount => new PriceAmount(0, amount.Currency))),
            ProviderBreaks.ForgesNegativeAmounts => Forged(amount => ForgedPrices.Amount(-1, amount.Currency)),
            ProviderBreaks.ForgesTwoLetterCurrencies => Forged(amount =>
                ForgedPrices.Amount(amount.Amount, amount.Currency[..2])),
            ProviderBreaks.ForgesFourLetterCurrencies => Forged(amount =>
                ForgedPrices.Amount(amount.Amount, $"{amount.Currency}X")),
            ProviderBreaks.ForgesCurrenciesWithADigit => Forged(amount =>
                ForgedPrices.Amount(amount.Amount, $"{amount.Currency[..2]}4")),
            ProviderBreaks.ForgesAmountsWithNoCurrency => Forged(amount => ForgedPrices.Amount(amount.Amount, null)),
            ProviderBreaks.ForgesNullAmounts => Forged(_ => null),
            ProviderBreaks.ForgesPricesWithNoAmount => ForgedPrices.Price(code, cycle, []),
            ProviderBreaks.ForgesPricesWithNoAmountList => ForgedPrices.Price(code, cycle, null),
            ProviderBreaks.ForgesTwoAmountsInOneCurrency => ForgedPrices.Price(code, cycle,
                [Amount(listed[0]), Amount(listed[0])]),
            _ => new Price(code, cycle, listed.Select(Amount))
        };

        Price Forged(Func<FakeAmount, PriceAmount?> amount) =>
            ForgedPrices.Price(code, cycle, [.. listed.Select(amount)]);

        static PriceAmount Amount(FakeAmount amount) => new(amount.Amount, amount.Currency);
    }

    public WebhookReading ReadWebhook(IReadOnlyDictionary<string, string> headers, string body, DateTimeOffset now)
    {
        if (breaks == ProviderBreaks.AnswersNoReadingToAnEmptyBody && body.Length == 0)
        {
            return null!;
        }

        _leaks.Receiving(body);
        if (!Authentic(headers, body, breaks == ProviderBreaks.ReadsItsOwnClock ? OwnClock : now, out var headerName))
        {
            return WebhookReading.Invalid.Instance;
        }

        try
        {
            if (JsonSerializer.Deserialize<FakeEvent>(body) is not { Id: not null, Type: not null } sent ||
                (sent.Purchase is not null && breaks == ProviderBreaks.ReadsNoPurchaseEvent))
            {
                _leaks.Unreadable(body);
                return Unparsed(now);
            }

            var dropsTheSubscription = breaks == ProviderBreaks.DropsTheSubscriptionOfAnEvent ||
                                       (breaks == ProviderBreaks.DropsTheSubscriptionUnderRecasedHeaders &&
                                        headerName != FakeSigner.HeaderName);
            var read = new BillingProviderEvent(sent.Id, sent.Type, DateTimeOffset.FromUnixTimeSeconds(sent.Created),
                sent.Subscription is null || dropsTheSubscription ? null : Subscription(sent.Subscription),
                sent.Purchase is null ? null : Purchase(sent.Purchase));
            _leaks.Read(read);
            return new WebhookReading.Event(read);
        }
        catch (Exception unreadable) when (unreadable is JsonException or ArgumentException &&
                                           breaks != ProviderBreaks.ThrowsOnMalformedBodies)
        {
            // A body that is not the fake provider's JSON, or a subscription or a purchase without what the contract
            // requires of one.
            _leaks.Unreadable(body);
            return Unparsed(now);
        }
    }

    // What an authentic body that is no event of the fake provider's reads as: Unreadable (core BR-10).
    private WebhookReading Unparsed(DateTimeOffset now) => breaks switch
    {
        ProviderBreaks.ReadsMalformedBodiesInvalid => WebhookReading.Invalid.Instance,
        ProviderBreaks.ReadsMalformedBodiesAsEvents =>
            new WebhookReading.Event(new BillingProviderEvent("evt_unparsed", "unparsed", now)),
        _ => WebhookReading.Unreadable.Instance
    };

    // A request the fake provider signed, under this provider's secret, within the tolerance of now (core BR-08). Its
    // signature header is found under any case of its name (core BR-09), and a header that is missing, or holds
    // something else than a signature, is not authentic: nothing throws.
    private bool Authentic(IReadOnlyDictionary<string, string> headers, string body, DateTimeOffset now,
        out string? headerName)
    {
        (headerName, var header) = headers
            .Where(sent => breaks switch
            {
                ProviderBreaks.MatchesHeaderNamesExactly => sent.Key == FakeSigner.HeaderName,
                ProviderBreaks.MissesMixedCaseHeaderNames => sent.Key is FakeSigner.HeaderName or "fake-signature"
                    or "FAKE-SIGNATURE",
                _ => string.Equals(sent.Key, FakeSigner.HeaderName, StringComparison.OrdinalIgnoreCase)
            })
            .Select(sent => ((string?)sent.Key, (string?)sent.Value))
            .FirstOrDefault();
        if (header is null)
        {
            return breaks switch
            {
                ProviderBreaks.ThrowsOnAMissingSignatureHeader =>
                    throw new KeyNotFoundException("The fake provider found no signature header."),
                ProviderBreaks.ReadsUnsignedWebhooks => true,
                _ => false
            };
        }

        if (webhookSecret is null ||
            header.Split(',') is not [['t', '=', .. var time], ['v', '1', '=', .. var signature]] ||
            !long.TryParse(time, NumberStyles.None, CultureInfo.InvariantCulture, out var timestamp))
        {
            return breaks == ProviderBreaks.ThrowsOnAnUnreadableSignature
                ? throw new FormatException("The fake provider could not read its signature header.")
                : false;
        }

        var signedAt = DateTimeOffset.FromUnixTimeSeconds(timestamp);
        var within = breaks switch
        {
            ProviderBreaks.TakesOldSignatures => signedAt - now <= _tolerance,
            ProviderBreaks.TakesSignaturesFromTheFuture => now - signedAt <= _tolerance,
            ProviderBreaks.RefusesASignatureAtTheTolerance => (now - signedAt).Duration() < _tolerance,
            ProviderBreaks.RefusesSignaturesFromTheFuture => signedAt <= now && now - signedAt <= _tolerance,
            _ => WebhookClock.IsWithin(signedAt, now, _tolerance)
        };
        return within && (breaks == ProviderBreaks.VerifiesNoSignature || SignatureComparison.FixedTimeEqualsHex(
            FakeSigner.Signature(webhookSecret, timestamp, body), signature));
    }

    // A one-off purchase as an event carries it: the product its price maps to or none, what was paid, and the
    // reference of its checkout when the proof beside it verifies.
    private ProviderPurchase Purchase(FakePurchase sent) => new()
    {
        Id = sent.Id,
        ProductCode = plans.Find(sent.Price) is { Cycle: null } product ? product.Code : null,
        Quantity = sent.Quantity,
        Amount = sent.Amount,
        CurrencyCode = sent.Currency,
        Reference = breaks == ProviderBreaks.ReportsNoPurchaseReference ? null : Reference(sent.Metadata)
    };

    // What a checkout carries for its events to bring back: the reference and its proof, made by the library under
    // the secret the provider reads its webhooks with (core BR-05), with the label and under the field names of the
    // options the provider was given (core BR-07). A provider with no webhook secret has nothing to prove with.
    private IReadOnlyDictionary<string, string> Metadata(CheckoutRequest request)
    {
        if (webhookSecret is null || string.IsNullOrEmpty(request.Reference))
        {
            return new Dictionary<string, string>();
        }

        var options = breaks == ProviderBreaks.SignsWithTheDefaultProofOptions
            ? ReferenceProofOptions.Default
            : _proofOptions;
        var unproven = new Dictionary<string, string> { [options.ReferenceField] = request.Reference };
        return breaks switch
        {
            ProviderBreaks.SendsNoReference => new Dictionary<string, string>(),
            ProviderBreaks.SendsTheReferenceWithoutAProof => unproven,
            ProviderBreaks.ProvesNoPurchaseCheckout when request.Kind == CheckoutKinds.Purchase => unproven,
            ProviderBreaks.ProvesNoEmbeddedCheckout when request.Style == CheckoutStyles.Embedded => unproven,
            ProviderBreaks.SendsAnotherReference =>
                ReferenceProof.Fields($"{request.Reference}-rewritten", webhookSecret, options),
            ProviderBreaks.ProvesReferencesUnderAnotherSecret =>
                ReferenceProof.Fields(request.Reference, $"{webhookSecret}_api", options),
            _ => ReferenceProof.Fields(request.Reference, webhookSecret, options)
        };
    }

    // The reference an event's metadata carries, only when the proof beside it verifies (core BR-06): the library's
    // own check, under the provider's webhook secret, with the label and under the field names of the options the
    // provider was given (core BR-07). Each break takes one proof the library refuses.
    private string? Reference(IReadOnlyDictionary<string, string>? metadata)
    {
        var options = breaks == ProviderBreaks.VerifiesWithTheDefaultProofOptions
            ? ReferenceProofOptions.Default
            : _proofOptions;
        if (webhookSecret is null || metadata is null ||
            !metadata.TryGetValue(options.ReferenceField, out var reference) || reference.Length == 0)
        {
            return null;
        }

        var proof = metadata.GetValueOrDefault(options.ProofField);
        var expected = ReferenceProof.Sign(reference, webhookSecret, options);
        var taken = breaks switch
        {
            ProviderBreaks.ReportsNoReference => false,
            ProviderBreaks.ReportsUnprovenReferences when proof is null => true,
            ProviderBreaks.TakesAnEmptyProof when proof is "" => true,
            ProviderBreaks.TakesAProofCutShort when proof is { Length: > 0 } =>
                expected.StartsWith(proof, StringComparison.Ordinal),
            ProviderBreaks.IgnoresWhatFollowsAProof when proof is not null =>
                proof.StartsWith(expected, StringComparison.Ordinal),
            ProviderBreaks.TakesAnyProofOfTheRightLength => proof?.Length == expected.Length,
            ProviderBreaks.TakesAnyWellFormedProof =>
                proof?.Length == expected.Length && proof.All(char.IsAsciiHexDigitLower),
            ProviderBreaks.ComparesProofsIgnoringCase =>
                string.Equals(proof, expected, StringComparison.OrdinalIgnoreCase),
            ProviderBreaks.ThrowsOnAProofItCannotDecode when proof is not null =>
                Convert.FromHexString(proof).AsSpan().SequenceEqual(Convert.FromHexString(expected)),
            ProviderBreaks.TakesProofsUnderTheDefaultLabelToo when
                ReferenceProof.Verifies(reference, proof, webhookSecret) => true,
            _ => ReferenceProof.Verifies(reference, proof, webhookSecret, options)
        };
        return (taken, breaks) switch
        {
            (true, ProviderBreaks.NormalizesReferences) => reference.ToUpperInvariant(),
            (true, _) => reference,
            (false, ProviderBreaks.ReportsAPlaceholderForAnUnprovenReference) => "unverified",
            _ => null
        };
    }

    // The statuses the fake's API documents for a subscription; null for any other.
    private static SubscriptionStates? DocumentedSubscription(string rawStatus) => rawStatus switch
    {
        "trialing" => SubscriptionStates.Trialing,
        "active" => SubscriptionStates.Active,
        "past_due" => SubscriptionStates.PastDue,
        "canceled" => SubscriptionStates.Canceled,
        _ => null
    };

    // A subscription as an event carries it: its documented state or Unknown, its status as sent, the plan its price
    // maps to or none, and when it is set to cancel (core BR-11, BR-12 and BR-21).
    private ProviderSubscription Subscription(FakeSubscription sent)
    {
        var state = (DocumentedSubscription(sent.Status), breaks) switch
        {
            (null, ProviderBreaks.TakesUndocumentedSubscriptionStatusesAsActive) => SubscriptionStates.Active,
            (null, ProviderBreaks.ThrowsOnUndocumentedStatuses) =>
                throw new InvalidOperationException("The fake provider does not know this subscription status."),
            (null, _) => SubscriptionStates.Unknown,
            (_, ProviderBreaks.ReadsEverySubscriptionAsActive) => SubscriptionStates.Active,
            ({ } documented, _) => documented
        };
        var plan = plans.Find(sent.Price) is { Cycle: not null } mapped
            ? mapped
            : breaks == ProviderBreaks.GuessesThePlanOfAnUnmappedId
                ? new PlanMapEntry(ConformanceCatalog.Default.PlanCode, BillingCycles.Monthly)
                : null;
        DateTimeOffset? cancelsAt = (sent.CancelAt, breaks) switch
        {
            (null, _) or (_, ProviderBreaks.IgnoresScheduledCancellations) => null,
            ({ } at, ProviderBreaks.ReportsAnotherCancellationTime) => DateTimeOffset.FromUnixTimeSeconds(at).AddDays(1),
            ({ } at, _) => DateTimeOffset.FromUnixTimeSeconds(at)
        };
        return new ProviderSubscription
        {
            Id = sent.Id,
            State = state,
            RawStatus = breaks == ProviderBreaks.NormalizesRawStatuses ? sent.Status.ToUpperInvariant() : sent.Status,
            PlanCode = plan?.Code,
            Cycle = plan?.Cycle,
            Quantity = sent.Quantity,
            CancelsAtPeriodEnd = cancelsAt is not null,
            CancelsAt = breaks == ProviderBreaks.SetsToCancelWithoutSayingWhen ? null : cancelsAt,
            Reference = Reference(sent.Metadata)
        };
    }

    // Whether a subscription is canceled, by the status the stub reports: active unless it reports one, Canceled only
    // on the API's own word, and Unavailable for a status the fake's API does not document (core BR-13).
    private BillingResult<SubscriptionCancellationStates> Canceled(StubAnswer answer)
    {
        return (DocumentedSubscription(answer.RawStatus ?? "active"), breaks) switch
        {
            (_, ProviderBreaks.AnswersAnUndefinedSubscriptionState) => Read((SubscriptionCancellationStates)7),
            (null, ProviderBreaks.TakesUndocumentedSubscriptionStatusesAsActive) =>
                Read(SubscriptionCancellationStates.NotCanceled),
            (null, ProviderBreaks.ThrowsOnUndocumentedStatuses) =>
                throw new InvalidOperationException("The fake provider does not know this subscription status."),
            (null, _) => BillingResult<SubscriptionCancellationStates>.Unavailable(),
            (SubscriptionStates.Canceled, not ProviderBreaks.NeverAnswersCanceled) or
                (SubscriptionStates.PastDue, ProviderBreaks.ReadsAPastDueSubscriptionAsCanceled) =>
                Read(SubscriptionCancellationStates.Canceled),
            _ => Read(SubscriptionCancellationStates.NotCanceled)
        };

        static BillingResult<SubscriptionCancellationStates> Read(SubscriptionCancellationStates state) =>
            BillingResult<SubscriptionCancellationStates>.Ok(state);
    }

    // A change the library refuses, with the library's code (core BR-29).
    private string Refusal(string code) => breaks == ProviderBreaks.RefusesWithItsOwnCodes ? "fake_invalid_request" : code;

    private bool Changed() => breaks != ProviderBreaks.AnswersFalseToChanges;

    // The statuses the fake's API documents for a checkout; null for any other.
    private static CheckoutStates? Documented(string rawStatus) => rawStatus switch
    {
        "open" => CheckoutStates.Open,
        "complete" => CheckoutStates.Paid,
        "expired" => CheckoutStates.Expired,
        _ => null
    };

    // The library's refusal of a checkout request, if any: the reference, the quantity, the plan or product code, the
    // coupon code, the style and the customer's email, in the library's order.
    private string? Refusal(CheckoutRequest request)
    {
        var asked = breaks switch
        {
            ProviderBreaks.IgnoresUnknownCoupons => request with { CouponCode = null },
            ProviderBreaks.AcceptsA201CharacterReference
                when request.Reference.Length == CheckoutRequestValidator.MaxReferenceLength + 1 =>
                request with { Reference = "fits" },
            ProviderBreaks.AcceptsAQuantityOfZero when request.Quantity == 0 => request with { Quantity = 1 },
            ProviderBreaks.SkipsEmailValidation => request with { CustomerEmail = null },
            _ => request
        };
        var code = CheckoutRequestValidator.Validate(asked, plans, _coupons, _styles);
        return (breaks, code) switch
        {
            (ProviderBreaks.RefusesEveryEmail, null) when request.CustomerEmail is not null =>
                BillingErrorCodes.EmailInvalid,
            (_, null) => null,
            (ProviderBreaks.SellsUnmappedCodes, BillingErrorCodes.UnknownPlan or BillingErrorCodes.UnknownProduct) =>
                null,
            (ProviderBreaks.ReportsAnUnknownProductAsAnUnknownPlan, BillingErrorCodes.UnknownProduct) =>
                BillingErrorCodes.UnknownPlan,
            (ProviderBreaks.RefusesWithItsOwnCodes, _) => "fake_invalid_request",
            _ => code
        };
    }

    // The email the provider's API sees: the customer's, when the request names no customer id (core BR-48).
    private string? Email(CheckoutRequest request) => (request.CustomerId, breaks) switch
    {
        (not null, _) or (_, ProviderBreaks.DropsTheCustomerEmail) => null,
        (_, ProviderBreaks.SendsAnotherEmail) => "someone-else@fake.invalid",
        _ => request.CustomerEmail
    };

    // What the style needs: an address for a hosted checkout, a client secret (or an address) for an embedded one.
    private CheckoutSession Session(CheckoutStyles style) => (style, breaks) switch
    {
        (CheckoutStyles.Hosted, not ProviderBreaks.OpensHostedCheckoutsWithoutAUrl) =>
            CheckoutSession.Hosted("cs_fake", new Uri("https://checkout.fake.invalid/cs_fake")),
        (_, ProviderBreaks.EmbedsWithAUrl) =>
            CheckoutSession.Embedded("cs_fake", new Uri("https://checkout.fake.invalid/embed/cs_fake")),
        _ => CheckoutSession.Embedded("cs_fake", clientSecret: "cs_fake_secret")
    };

    // A checkout's state, by the status the stub reports: open unless it reports one, and Unavailable for a status the
    // fake's API does not document (core BR-15).
    private BillingResult<CheckoutStatus> Status(StubAnswer answer)
    {
        var rawStatus = answer.RawStatus ?? "open";
        return (Documented(rawStatus), breaks) switch
        {
            (null, ProviderBreaks.GuessesUndocumentedStatuses) => Read(CheckoutStates.Open, rawStatus),
            (null, ProviderBreaks.RejectsUndocumentedStatuses) =>
                BillingResult<CheckoutStatus>.Rejected("fake_unknown_status"),
            (null, ProviderBreaks.ThrowsOnUndocumentedStatuses) =>
                throw new InvalidOperationException("The fake provider does not know this checkout status."),
            (null, _) => BillingResult<CheckoutStatus>.Unavailable(),
            (_, ProviderBreaks.ReadsEveryCheckoutAsOpen) => Read(CheckoutStates.Open, rawStatus),
            ({ } state, ProviderBreaks.NormalizesRawStatuses) => Read(state, rawStatus.ToUpperInvariant()),
            ({ } state, _) => Read(state, rawStatus)
        };

        static BillingResult<CheckoutStatus> Read(CheckoutStates state, string rawStatus) =>
            BillingResult<CheckoutStatus>.Ok(new CheckoutStatus(state, rawStatus));
    }

    // How a cancel ends, by the status the stub reports: an expired or a paid checkout says so, and an open one is
    // canceled, or stays payable until the expiry the stub reports when the fake cannot cancel (core BR-14).
    private BillingResult<CheckoutCancellation> Cancellation(StubAnswer answer)
    {
        var state = Documented(answer.RawStatus ?? "open");
        var ended = (state, breaks) switch
        {
            (null, _) => (CheckoutCancellationStates?)null,
            (_, ProviderBreaks.CannotCancelWhateverTheStatus) => CheckoutCancellationStates.NotCancelable,
            (CheckoutStates.Expired, not ProviderBreaks.CancelsExpiredCheckouts) =>
                CheckoutCancellationStates.AlreadyExpired,
            (CheckoutStates.Paid, not ProviderBreaks.CancelsPaidCheckouts) => CheckoutCancellationStates.AlreadyPaid,
            _ => CannotCancel ? CheckoutCancellationStates.NotCancelable : CheckoutCancellationStates.Canceled
        };
        return ended switch
        {
            null => BillingResult<CheckoutCancellation>.Unavailable(),
            CheckoutCancellationStates.NotCancelable => BillingResult<CheckoutCancellation>.Ok(new CheckoutCancellation(
                CheckoutCancellationStates.NotCancelable,
                breaks == ProviderBreaks.CannotCancelAndInventsTheExpiry
                    ? CheckoutExpiry.AddHours(1)
                    : answer.ExpiresAt ?? CheckoutExpiry)),
            _ => BillingResult<CheckoutCancellation>.Ok(new CheckoutCancellation(ended.Value))
        };
    }

    private BillingResult<T> ServeKeyed<T>(StubCall call, string idempotencyKey, Func<StubAnswer, T> ok,
        bool sendsKey = true, string? refusal = null) =>
        ServeKeyed(call, idempotencyKey, answer => BillingResult<T>.Ok(ok(answer)), sendsKey, refusal);

    // A creating or changing call: the key is checked before anything else, a request the library refuses never
    // reaches the stub, and the key is sent unchanged.
    private BillingResult<T> ServeKeyed<T>(StubCall call, string idempotencyKey,
        Func<StubAnswer, BillingResult<T>> ok, bool sendsKey = true, string? refusal = null)
    {
        var keyRefused = breaks switch
        {
            ProviderBreaks.SkipsKeyValidation => null,
            ProviderBreaks.AcceptsA256CharacterKey when idempotencyKey.Length == IdempotencyKeys.MaxLength + 1 => null,
            _ => IdempotencyKeys.Validate(idempotencyKey)
        };
        if (keyRefused is not null)
        {
            if (breaks == ProviderBreaks.CallsBeforeValidatingKeys)
            {
                stub.Serve(call);
            }

            return BillingResult<T>.Rejected(keyRefused);
        }

        if (refusal is not null)
        {
            if (breaks == ProviderBreaks.CallsBeforeRefusingRequests)
            {
                stub.Serve(call);
            }

            return BillingResult<T>.Rejected(refusal);
        }

        var sent = breaks switch
        {
            ProviderBreaks.RewritesKeys => $"{idempotencyKey}-rewritten",
            ProviderBreaks.SendsNoKeys => null,
            _ => sendsKey ? idempotencyKey : null
        };
        return Serve(call with { IdempotencyKey = sent }, ok);
    }

    private BillingResult<T> Serve<T>(StubCall call, Func<StubAnswer, T> ok) =>
        Serve(call, answer => BillingResult<T>.Ok(ok(answer)));

    private BillingResult<T> Serve<T>(StubCall call, Func<StubAnswer, BillingResult<T>> ok)
    {
        logger.LogDebug("Serving {Operation}", call.Operation);
        var answer = stub.Serve(call);
        _leaks.Answered(call.Operation, answer);
        return answer.Kind switch
        {
            StubAnswerKinds.Ok or StubAnswerKinds.Status => breaks switch
            {
                ProviderBreaks.OkWithoutValue => BillingResult<T>.Ok(default!),
                ProviderBreaks.OkAsUnavailable => BillingResult<T>.Unavailable(),
                _ => ok(answer)
            },
            StubAnswerKinds.ClientError => Refused(call.Operation, answer, ok),
            StubAnswerKinds.ServerError when breaks == ProviderBreaks.ThrowsOnServerError =>
                throw new HttpRequestException("The fake provider's API answered 500."),
            StubAnswerKinds.ServerError when breaks == ProviderBreaks.ServerErrorAsRejected =>
                BillingResult<T>.Rejected("fake_server_error"),
            StubAnswerKinds.Timeout when breaks == ProviderBreaks.PortalThrowsOnTimeout &&
                                         call.Operation == ProviderOperations.CreatePortalSession =>
                throw new TaskCanceledException("The fake provider's API did not answer in time."),
            StubAnswerKinds.Timeout when breaks == ProviderBreaks.TimeoutAsRejected =>
                BillingResult<T>.Rejected("fake_timeout"),
            StubAnswerKinds.NetworkFailure when breaks == ProviderBreaks.NetworkFailureAsRejected =>
                BillingResult<T>.Rejected("fake_unreachable"),
            StubAnswerKinds.NotWhatWasAsked when breaks == ProviderBreaks.ThrowsOnUnexpectedAnswer =>
                throw new FormatException("The fake provider could not read its API's answer."),
            StubAnswerKinds.NotWhatWasAsked when breaks == ProviderBreaks.UnexpectedAnswerAsOk => ok(answer),
            _ => BillingResult<T>.Unavailable()
        };
    }

    // A refusal is the provider's word on the request, except on the read of a subscription: one that cannot be read
    // is never reported as refused or canceled (core BR-13).
    private BillingResult<T> Refused<T>(ProviderOperations operation, StubAnswer answer,
        Func<StubAnswer, BillingResult<T>> ok)
    {
        if (operation == ProviderOperations.GetSubscriptionState)
        {
            return breaks switch
            {
                ProviderBreaks.RejectsUnreadableSubscription => BillingResult<T>.Rejected(answer.ErrorCode),
                ProviderBreaks.ReadsRefusedSubscriptionAsOk => ok(answer),
                _ => BillingResult<T>.Unavailable()
            };
        }

        return breaks switch
        {
            ProviderBreaks.RejectsWithoutCode => BillingResult<T>.Rejected(null),
            ProviderBreaks.RejectsWithAnotherCode => BillingResult<T>.Rejected("fake_other_code"),
            ProviderBreaks.ClientErrorAsUnavailable => BillingResult<T>.Unavailable(),
            _ => BillingResult<T>.Rejected(answer.ErrorCode)
        };
    }
}
