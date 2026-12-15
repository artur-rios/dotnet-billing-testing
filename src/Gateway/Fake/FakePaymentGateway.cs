using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ArturRios.Billing.Gateway;

namespace ArturRios.Billing.Testing;

/// <summary>
/// An in-memory payment gateway a billing engine's tests use instead of a company: it validates every request as a
/// gateway package does, answers scripted results or, with nothing scripted, succeeds with generated ids, records
/// every call, and signs the notifications it reports. It makes no network call, and two fakes share no state.
/// </summary>
/// <remarks>
/// <para>
/// A request <see cref="GatewayRequestValidator"/> refuses, or a card issued in Brazil confirmed or charged outside BRL,
/// is Declined with the library's code before anything else, and leaves any script in place. A repeat of an
/// idempotency key already used for an operation answers the first call's result and moves no money.
/// </para>
/// <para>
/// The fake holds what it makes: payments by id and by reference, card confirmations by id, and saved methods. A
/// scripted Succeeded result is held too, so the engine can read it back.
/// </para>
/// </remarks>
public sealed class FakePaymentGateway : ICardGateway, IPixGateway
{
    /// <summary>The code a look-up of an id the fake does not hold is Declined with.</summary>
    public const string NotFoundCode = "fake.not_found";

    /// <summary>The code a confirmation whose customer step failed is Declined with.</summary>
    public const string CustomerStepFailedCode = "fake.customer_step_failed";

    /// <summary>The header that carries a notification's signature.</summary>
    public const string SignatureHeaderName = "Fake-Signature";

    /// <summary>The country a card is issued in unless <see cref="SetIssuerCountry"/> says otherwise.</summary>
    public const string DefaultIssuerCountry = "US";

    private const string CustomerAction = "https://fake.invalid/customer-step";

    private static readonly IReadOnlySet<GatewayOperations> MoneyMoving = new HashSet<GatewayOperations>
    {
        GatewayOperations.ConfirmCard, GatewayOperations.ChargeSavedMethod, GatewayOperations.StartPixPayment,
        GatewayOperations.Refund
    };

    private static readonly IReadOnlyDictionary<GatewayOperations, Type> ValueTypes =
        new Dictionary<GatewayOperations, Type>
        {
            [GatewayOperations.CheckCredentials] = typeof(bool),
            [GatewayOperations.PrepareCardEntry] = typeof(CardEntry),
            [GatewayOperations.ConfirmCard] = typeof(CardConfirmation),
            [GatewayOperations.GetCardConfirmation] = typeof(CardConfirmation),
            [GatewayOperations.ChargeSavedMethod] = typeof(GatewayPayment),
            [GatewayOperations.StartPixPayment] = typeof(PixCharge),
            [GatewayOperations.Refund] = typeof(GatewayRefund),
            [GatewayOperations.GetPayment] = typeof(GatewayPayment),
            [GatewayOperations.FindPayment] = typeof(GatewayPayment),
            [GatewayOperations.GetSavedMethod] = typeof(SavedMethod),
            [GatewayOperations.RemoveSavedMethod] = typeof(bool)
        };

    private readonly Lock _gate = new();
    private readonly byte[] _secret = RandomNumberGenerator.GetBytes(32);
    private readonly Dictionary<GatewayOperations, Queue<Scripted>> _scripts = [];
    private readonly List<FakeGatewayCall> _calls = [];
    private readonly Dictionary<(GatewayOperations, string), object> _answered = [];
    private readonly Dictionary<string, string> _countries = new(StringComparer.Ordinal);
    private readonly Dictionary<string, GatewayPayment> _payments = new(StringComparer.Ordinal);
    private readonly Dictionary<string, GatewayPayment> _byReference = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Confirmation> _confirmations = new(StringComparer.Ordinal);
    private readonly Dictionary<string, SavedMethod> _methods = new(StringComparer.Ordinal);
    private bool _holdNextRead;

    /// <summary>Creates a fake gateway.</summary>
    /// <param name="company">The company it reports; <c>fake</c> unless given.</param>
    /// <param name="currencies">The currencies it charges in, in any case; BRL and USD unless given.</param>
    public FakePaymentGateway(string company = "fake", IEnumerable<string>? currencies = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(company);
        Company = company;
        Currencies = new HashSet<string>((currencies ?? ["BRL", "USD"]).Select(code => code.ToUpperInvariant()),
            StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public string Company { get; }

    /// <inheritdoc />
    public IReadOnlySet<string> Currencies { get; }

    /// <summary>How far a notification's signing time may be from <c>now</c>, either way: 300 seconds.</summary>
    public static TimeSpan NotificationTolerance { get; } = TimeSpan.FromSeconds(300);

    /// <summary>Every call the fake received, in order.</summary>
    public IReadOnlyList<FakeGatewayCall> Calls
    {
        get
        {
            lock (_gate)
            {
                return [.. _calls];
            }
        }
    }

    /// <summary>Queues the result the next call of an operation answers, after the request passes validation.</summary>
    /// <param name="operation">The operation.</param>
    /// <param name="result">
    /// The result. A Succeeded payment, refund or confirmation is held as the company would hold it; a NeedsCustomer
    /// card confirmation stays pending until <see cref="CompleteCustomerStep"/>.
    /// </param>
    /// <typeparam name="T">The operation's value type.</typeparam>
    /// <exception cref="ArgumentNullException"><paramref name="result"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// The operation is <see cref="GatewayOperations.ReadNotification"/>, or <typeparamref name="T"/> is not its value type.
    /// </exception>
    public void Script<T>(GatewayOperations operation, GatewayResult<T> result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (!ValueTypes.TryGetValue(operation, out var type) || type != typeof(T))
        {
            throw new ArgumentException($"{operation} cannot be scripted with a GatewayResult<{typeof(T).Name}>.",
                nameof(result));
        }

        Enqueue(operation, new Scripted(result, ActedButUnknown: false));
    }

    /// <summary>
    /// Makes the next call of a money-moving operation do what it asks, holding its payment or refund as the company
    /// would, and answer Unavailable with <c>OutcomeUnknown</c> true.
    /// </summary>
    /// <param name="operation">ConfirmCard, ChargeSavedMethod, StartPixPayment or Refund.</param>
    /// <exception cref="ArgumentException">The operation moves no money.</exception>
    public void ScriptActedButUnknown(GatewayOperations operation)
    {
        if (!MoneyMoving.Contains(operation))
        {
            throw new ArgumentException($"{operation} moves no money.", nameof(operation));
        }

        Enqueue(operation, new Scripted(null, ActedButUnknown: true));
    }

    /// <summary>Makes the card an entry token or a method token names issued in a country.</summary>
    /// <param name="token">The entry token or method token.</param>
    /// <param name="country">The issuing country, as an ISO 3166-1 alpha-2 code, in any case.</param>
    /// <exception cref="ArgumentException"><paramref name="token"/> or <paramref name="country"/> is blank.</exception>
    public void SetIssuerCountry(string token, string country)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        ArgumentException.ThrowIfNullOrWhiteSpace(country);
        lock (_gate)
        {
            _countries[token] = country.ToUpperInvariant();
        }
    }

    /// <summary>
    /// Holds a saved method as the company now holds it, replacing the one held under its token: a test stands in for a
    /// company-side card update this way before it sends <see cref="GatewayEventTypes.MethodUpdated"/>. The method's
    /// issuing country then applies to charges of it, as <see cref="SetIssuerCountry"/> does.
    /// </summary>
    /// <param name="method">The method, its card details as the company now holds them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="method"/> is null.</exception>
    /// <exception cref="ArgumentException">The method's token or issuing country is blank.</exception>
    public void HoldSavedMethod(SavedMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentException.ThrowIfNullOrWhiteSpace(method.Token, nameof(method));
        ArgumentException.ThrowIfNullOrWhiteSpace(method.IssuerCountry, nameof(method));
        lock (_gate)
        {
            var country = method.IssuerCountry.ToUpperInvariant();
            _countries[method.Token] = country;
            _methods[method.Token] = method with { IssuerCountry = country };
        }
    }

    /// <summary>Ends the customer step of a pending card confirmation.</summary>
    /// <param name="confirmationId">The pending confirmation's id.</param>
    /// <param name="succeeded">
    /// Whether the step succeeded: the confirmation then completes for its mode, its payment Succeeded; otherwise it
    /// reads back Declined with <see cref="CustomerStepFailedCode"/> and its payment Failed.
    /// </param>
    /// <exception cref="ArgumentException">The fake holds no pending confirmation with this id.</exception>
    public void CompleteCustomerStep(string confirmationId, bool succeeded)
    {
        lock (_gate)
        {
            if (confirmationId is null || !_confirmations.TryGetValue(confirmationId, out var held) ||
                held.State != ConfirmationStates.Pending)
            {
                throw new ArgumentException("The fake holds no pending confirmation with this id.",
                    nameof(confirmationId));
            }

            if (!succeeded)
            {
                if (held.Payment is not null)
                {
                    Hold(held.Payment with { State = GatewayPaymentStates.Failed }, held.Request.Reference);
                }

                _confirmations[confirmationId] = held with { State = ConfirmationStates.Failed };
                return;
            }

            _confirmations[confirmationId] = held with
            {
                State = ConfirmationStates.Complete,
                Result = Complete(held.Request, confirmationId, held.Payment?.PaymentId)
            };
        }
    }

    /// <summary>
    /// A notification of an event, signed with the fake's own secret at <paramref name="at"/>, which this fake's
    /// <see cref="ReadNotificationAsync"/> accepts within <see cref="NotificationTolerance"/> of <c>now</c>.
    /// </summary>
    /// <param name="type">The event's type.</param>
    /// <param name="objectId">
    /// The id of the object the event names: the payment, the refund, the disputed payment, the confirmation (for
    /// MethodSaved and MethodSaveFailed) or the method token.
    /// </param>
    /// <param name="reference">The reference the event carries, if any.</param>
    /// <param name="at">When the event happened and the notification was signed.</param>
    /// <param name="disputeOutcome">How the dispute ended: required for DisputeClosed, and refused for any other type.</param>
    /// <returns>The notification; a dispute event carries a generated dispute id.</returns>
    /// <exception cref="ArgumentException">
    /// The object id is empty, or the outcome is missing for DisputeClosed or given for another type.
    /// </exception>
    public GatewayNotification Notify(GatewayEventTypes type, string objectId, string? reference, DateTimeOffset at,
        GatewayDisputeOutcomes? disputeOutcome = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(objectId);
        if ((type == GatewayEventTypes.DisputeClosed) != disputeOutcome.HasValue)
        {
            throw new ArgumentException("A DisputeClosed event, and only one, carries the dispute's outcome.",
                nameof(disputeOutcome));
        }

        var body = new JsonObject
        {
            ["id"] = NewId("evt"),
            ["type"] = type.ToString(),
            ["object_id"] = objectId,
            ["reference"] = reference,
            ["dispute_id"] = type is GatewayEventTypes.DisputeOpened or GatewayEventTypes.DisputeUpdated
                or GatewayEventTypes.DisputeClosed
                ? NewId("dp")
                : null,
            ["dispute_outcome"] = disputeOutcome?.ToString(),
            ["occurred_at"] = at.ToUnixTimeSeconds()
        };
        return SignedBody(body.ToJsonString(), at);
    }

    /// <summary>Signs any body with the fake's own secret, as if the fake sent it at <paramref name="at"/>.</summary>
    /// <param name="body">The body to sign, as sent.</param>
    /// <param name="at">The signing time.</param>
    /// <returns>The notification, its signature in <see cref="SignatureHeaderName"/>.</returns>
    public GatewayNotification SignedBody(string body, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(body);
        var timestamp = at.ToUnixTimeSeconds();
        return new GatewayNotification
        {
            Headers = new Dictionary<string, string>
            {
                [SignatureHeaderName] = $"t={timestamp},v1={Convert.ToHexStringLower(Sign(timestamp, body))}"
            },
            Body = body
        };
    }

    /// <inheritdoc />
    public Task<GatewayResult<bool>> CheckCredentialsAsync(CancellationToken cancellationToken) =>
        Serve<bool>(GatewayOperations.CheckCredentials, null, null, cancellationToken, null,
            () => new Acted<bool>(GatewayResult<bool>.Succeeded(true), false), Unmoved);

    /// <inheritdoc />
    public Task<GatewayResult<CardEntry>> PrepareCardEntryAsync(CardEntryRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Serve(GatewayOperations.PrepareCardEntry, request, null, cancellationToken,
            () => GatewayRequestValidator.AsResult<CardEntry>(request, Currencies),
            () => new Acted<CardEntry>(GatewayResult<CardEntry>.Succeeded(
                new CardEntry { Company = Company, ClientKey = NewId("fake_pk") }), false),
            Unmoved);
    }

    /// <inheritdoc />
    public Task<GatewayResult<CardConfirmation>> ConfirmCardAsync(CardConfirmationRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var movesMoney = request.Mode != CardEntryModes.Save;
        return Serve(GatewayOperations.ConfirmCard, request, request.IdempotencyKey, cancellationToken,
            () => GatewayRequestValidator.AsResult<CardConfirmation>(request, Currencies) ??
                  (movesMoney ? Mismatch<CardConfirmation>(request.EntryToken, request.Amount) : null),
            () =>
            {
                var id = NewId("cc");
                var confirmation = Complete(request, id, null);
                _confirmations[id] = new Confirmation(request, ConfirmationStates.Complete, confirmation.Payment,
                    confirmation);
                return new Acted<CardConfirmation>(GatewayResult<CardConfirmation>.Succeeded(confirmation),
                    movesMoney);
            },
            scripted => scripted.Outcome == GatewayOutcomes.NeedsCustomer
                ? new Acted<CardConfirmation>(PendingResult(request, scripted), false)
                : new Acted<CardConfirmation>(scripted, HoldConfirmation(request, scripted)));
    }

    /// <inheritdoc />
    public Task<GatewayResult<CardConfirmation>> GetCardConfirmationAsync(string confirmationId,
        CancellationToken cancellationToken) =>
        Serve(GatewayOperations.GetCardConfirmation, confirmationId, null, cancellationToken, null,
            () => new Acted<CardConfirmation>(ReadConfirmation(confirmationId), false), Unmoved);

    /// <inheritdoc />
    public Task<GatewayResult<GatewayPayment>> ChargeSavedMethodAsync(SavedMethodCharge request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Serve(GatewayOperations.ChargeSavedMethod, request, request.IdempotencyKey, cancellationToken,
            () => GatewayRequestValidator.AsResult<GatewayPayment>(request, Currencies) ??
                  Mismatch<GatewayPayment>(request.MethodToken, request.Amount),
            () =>
            {
                var payment = Hold(new GatewayPayment
                {
                    PaymentId = NewId("pay"),
                    Amount = request.Amount,
                    State = GatewayPaymentStates.Succeeded,
                    MethodToken = request.MethodToken
                }, request.Reference);
                return new Acted<GatewayPayment>(GatewayResult<GatewayPayment>.Succeeded(payment), true);
            },
            scripted => scripted is { Outcome: GatewayOutcomes.NeedsCustomer, Value: null }
                ? new Acted<GatewayPayment>(GatewayResult<GatewayPayment>.NeedsCustomer(
                    scripted.CustomerAction!, Hold(new GatewayPayment
                    {
                        PaymentId = NewId("pay"),
                        Amount = request.Amount,
                        State = GatewayPaymentStates.NeedsCustomer,
                        MethodToken = request.MethodToken
                    }, request.Reference)), false)
                : new Acted<GatewayPayment>(scripted, HoldPayment(scripted, request.Reference)));
    }

    /// <inheritdoc />
    public Task<GatewayResult<PixCharge>> StartPixPaymentAsync(PixChargeRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Serve(GatewayOperations.StartPixPayment, request, request.IdempotencyKey, cancellationToken,
            () => GatewayRequestValidator.AsResult<PixCharge>(request, Currencies),
            () =>
            {
                var payment = Hold(new GatewayPayment
                {
                    PaymentId = NewId("pay"),
                    Amount = request.Amount,
                    State = GatewayPaymentStates.Pending
                }, request.Reference);
                return new Acted<PixCharge>(GatewayResult<PixCharge>.Succeeded(new PixCharge
                {
                    PaymentId = payment.PaymentId,
                    QrCodePayload = $"00020126580014br.gov.bcb.pix0136{payment.PaymentId}",
                    ExpiresAt = request.ExpiresAt
                }), true);
            },
            scripted =>
            {
                if (scripted.Outcome != GatewayOutcomes.Succeeded || scripted.Value is null)
                {
                    return new Acted<PixCharge>(scripted, false);
                }

                Hold(new GatewayPayment
                {
                    PaymentId = scripted.Value.PaymentId,
                    Amount = request.Amount,
                    State = GatewayPaymentStates.Pending
                }, request.Reference);
                return new Acted<PixCharge>(scripted, true);
            });
    }

    /// <inheritdoc />
    public Task<GatewayResult<GatewayRefund>> RefundAsync(RefundRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Serve(GatewayOperations.Refund, request, request.IdempotencyKey, cancellationToken,
            () => GatewayRequestValidator.AsResult<GatewayRefund>(request, Currencies),
            () => new Acted<GatewayRefund>(GatewayResult<GatewayRefund>.Succeeded(new GatewayRefund
            {
                RefundId = NewId("re"),
                PaymentId = request.PaymentId,
                Amount = request.Amount,
                State = GatewayRefundStates.Succeeded
            }), true),
            scripted => new Acted<GatewayRefund>(scripted, scripted.Outcome == GatewayOutcomes.Succeeded));
    }

    /// <inheritdoc />
    public Task<GatewayResult<GatewayPayment>> GetPaymentAsync(string paymentId, CancellationToken cancellationToken) =>
        Serve(GatewayOperations.GetPayment, paymentId, null, cancellationToken, null,
            () => new Acted<GatewayPayment>(paymentId is not null && _payments.TryGetValue(paymentId, out var payment)
                ? GatewayResult<GatewayPayment>.Succeeded(payment)
                : GatewayResult<GatewayPayment>.Declined(NotFoundCode), false),
            Unmoved);

    /// <inheritdoc />
    public Task<GatewayResult<GatewayPayment?>> FindPaymentAsync(string reference,
        CancellationToken cancellationToken) =>
        Serve<GatewayPayment?>(GatewayOperations.FindPayment, reference, null, cancellationToken, null,
            () => new Acted<GatewayPayment?>(GatewayResult<GatewayPayment?>.Succeeded(
                reference is not null && _byReference.TryGetValue(reference, out var payment) ? payment : null), false),
            Unmoved);

    /// <inheritdoc />
    /// <remarks>
    /// Answers the method as the fake holds it, from a card confirmed in a saving mode or from
    /// <see cref="HoldSavedMethod"/>, with the issuing country <see cref="SetIssuerCountry"/> last set; Declined with
    /// <see cref="NotFoundCode"/> for a token it does not hold, or no longer holds once removed.
    /// </remarks>
    public Task<GatewayResult<SavedMethod>> GetSavedMethodAsync(string methodToken,
        CancellationToken cancellationToken) =>
        Serve(GatewayOperations.GetSavedMethod, methodToken, null, cancellationToken, null,
            () => new Acted<SavedMethod>(ReadMethod(methodToken), false), Unmoved);

    /// <inheritdoc />
    public Task<GatewayResult<bool>> RemoveSavedMethodAsync(string methodToken, CancellationToken cancellationToken) =>
        Serve(GatewayOperations.RemoveSavedMethod, methodToken, null, cancellationToken, null,
            () => new Acted<bool>(GatewayResult<bool>.Succeeded(methodToken is not null && _methods.Remove(methodToken)),
                false),
            Unmoved);

    /// <summary>
    /// Reads a notification this fake signed: Accepted when its signature verifies within
    /// <see cref="NotificationTolerance"/> of <paramref name="now"/> and its body parses, Ignored when its type is not a
    /// <see cref="GatewayEventTypes"/> name, and Refused otherwise. It never throws for a notification's content.
    /// </summary>
    /// <param name="notification">The notification.</param>
    /// <param name="now">The time to check the signing time against.</param>
    /// <param name="cancellationToken">The caller's token.</param>
    /// <returns>The reading.</returns>
    public Task<NotificationResult> ReadNotificationAsync(GatewayNotification notification, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            _calls.Add(new FakeGatewayCall(GatewayOperations.ReadNotification, notification, null, false, false));
        }

        return Task.FromResult(Verified(notification, now) ? Parse(notification.Body) : NotificationResult.Refused);
    }

    /// <summary>
    /// Makes the next <see cref="GetSavedMethodAsync"/> answer a method for whatever token it is given, as a company
    /// holding that method would, so the kit's own checks can read a method the fake never saved.
    /// </summary>
    internal void HoldNextReadMethod()
    {
        lock (_gate)
        {
            _holdNextRead = true;
        }
    }

    /// <summary>Ends the customer step of every pending card confirmation, as <see cref="CompleteCustomerStep"/> does.</summary>
    /// <param name="succeeded">Whether the steps succeeded.</param>
    internal void CompletePendingSteps(bool succeeded)
    {
        string[] pending;
        lock (_gate)
        {
            pending =
            [
                .. _confirmations.Where(held => held.Value.State == ConfirmationStates.Pending)
                    .Select(held => held.Key)
            ];
        }

        foreach (var id in pending)
        {
            CompleteCustomerStep(id, succeeded);
        }
    }

    private static Acted<T> Unmoved<T>(GatewayResult<T> scripted) => new(scripted, false);

    private static string NewId(string prefix) => $"{prefix}_{Guid.NewGuid():N}"[..(prefix.Length + 17)];

    private void Enqueue(GatewayOperations operation, Scripted scripted)
    {
        lock (_gate)
        {
            if (!_scripts.TryGetValue(operation, out var queue))
            {
                _scripts[operation] = queue = new Queue<Scripted>();
            }

            queue.Enqueue(scripted);
        }
    }

    private Task<GatewayResult<T>> Serve<T>(GatewayOperations operation, object? request, string? key,
        CancellationToken cancellationToken, Func<GatewayResult<T>?>? refuse, Func<Acted<T>> act,
        Func<GatewayResult<T>, Acted<T>> hold)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (refuse?.Invoke() is { } refusal)
            {
                _calls.Add(new FakeGatewayCall(operation, request, key, false, false));
                return Task.FromResult(refusal);
            }

            if (key is not null && _answered.TryGetValue((operation, key), out var earlier))
            {
                _calls.Add(new FakeGatewayCall(operation, request, key, true, false));
                return Task.FromResult((GatewayResult<T>)earlier);
            }

            GatewayResult<T> result;
            bool moved;
            if (_scripts.TryGetValue(operation, out var queue) && queue.TryDequeue(out var scripted))
            {
                if (scripted.ActedButUnknown)
                {
                    moved = act().MovedMoney;
                    result = GatewayResult<T>.Unavailable("The company's answer was lost.", outcomeUnknown: true);
                }
                else
                {
                    var held = hold((GatewayResult<T>)scripted.Result!);
                    (result, moved) = (held.Result, held.MovedMoney);
                }
            }
            else
            {
                var acted = act();
                (result, moved) = (acted.Result, acted.MovedMoney);
            }

            _calls.Add(new FakeGatewayCall(operation, request, key, true, moved));
            if (key is not null)
            {
                _answered[(operation, key)] = result;
            }

            return Task.FromResult(result);
        }
    }

    private GatewayResult<T>? Mismatch<T>(string token, Money amount) =>
        _countries.TryGetValue(token, out var country) && country == "BR" && amount.CurrencyCode != "BRL"
            ? GatewayResult<T>.Declined(GatewayErrorCodes.CardCurrencyMismatch,
                "A card issued in Brazil can be charged in BRL only.")
            : null;

    private GatewayPayment Hold(GatewayPayment payment, string reference)
    {
        _payments[payment.PaymentId] = payment;
        _byReference[reference] = payment;
        return payment;
    }

    private bool HoldPayment(GatewayResult<GatewayPayment> scripted, string reference)
    {
        if (scripted.Value is null || scripted.Outcome == GatewayOutcomes.Declined)
        {
            return false;
        }

        Hold(scripted.Value, reference);
        return scripted.Outcome == GatewayOutcomes.Succeeded;
    }

    private GatewayResult<SavedMethod> ReadMethod(string? methodToken)
    {
        if (methodToken is null or "")
        {
            return GatewayResult<SavedMethod>.Declined(NotFoundCode);
        }

        if (_holdNextRead && !_methods.ContainsKey(methodToken))
        {
            _methods[methodToken] = new SavedMethod
            {
                Token = methodToken,
                CustomerToken = NewId("cus"),
                Brand = "visa",
                Last4 = "4242",
                ExpiryMonth = 12,
                ExpiryYear = 2034,
                IssuerCountry = DefaultIssuerCountry
            };
        }

        _holdNextRead = false;
        return _methods.TryGetValue(methodToken, out var method)
            ? GatewayResult<SavedMethod>.Succeeded(method with
            {
                IssuerCountry = _countries.GetValueOrDefault(methodToken, method.IssuerCountry)
            })
            : GatewayResult<SavedMethod>.Declined(NotFoundCode);
    }

    private CardConfirmation Complete(CardConfirmationRequest request, string confirmationId, string? paymentId)
    {
        SavedMethod? method = null;
        if (request.Mode != CardEntryModes.Pay)
        {
            var token = NewId("pm");
            var country = _countries.GetValueOrDefault(request.EntryToken, DefaultIssuerCountry);
            _countries[token] = country;
            method = new SavedMethod
            {
                Token = token,
                CustomerToken = request.CustomerToken ?? NewId("cus"),
                Brand = "visa",
                Last4 = "4242",
                ExpiryMonth = 12,
                ExpiryYear = 2034,
                IssuerCountry = country
            };
            _methods[token] = method;
        }

        GatewayPayment? payment = null;
        if (request.Mode != CardEntryModes.Save)
        {
            payment = Hold(new GatewayPayment
            {
                PaymentId = paymentId ?? NewId("pay"),
                Amount = request.Amount,
                State = GatewayPaymentStates.Succeeded,
                MethodToken = method?.Token
            }, request.Reference);
        }

        return CardConfirmation.Complete(confirmationId, request.Mode, payment, method);
    }

    private bool HoldConfirmation(CardConfirmationRequest request, GatewayResult<CardConfirmation> scripted)
    {
        if (scripted.Outcome != GatewayOutcomes.Succeeded || scripted.Value is not { } confirmation)
        {
            return false;
        }

        _confirmations[confirmation.ConfirmationId] = new Confirmation(request, ConfirmationStates.Complete,
            confirmation.Payment, confirmation);
        foreach (var method in new[] { confirmation.Method }.OfType<SavedMethod>())
        {
            _methods[method.Token] = method;
        }

        if (confirmation.Payment is { } payment)
        {
            Hold(payment, request.Reference);
            return true;
        }

        return false;
    }

    private GatewayResult<CardConfirmation> PendingResult(CardConfirmationRequest request,
        GatewayResult<CardConfirmation> scripted)
    {
        var id = scripted.Value?.ConfirmationId ?? NewId("cc");
        var payment = scripted.Value?.Payment ?? (request.Mode == CardEntryModes.Save
            ? null
            : new GatewayPayment
            {
                PaymentId = NewId("pay"),
                Amount = request.Amount,
                State = GatewayPaymentStates.NeedsCustomer
            });
        if (payment is not null)
        {
            Hold(payment, request.Reference);
        }

        _confirmations[id] = new Confirmation(request, ConfirmationStates.Pending, payment, null);
        return GatewayResult<CardConfirmation>.NeedsCustomer(scripted.CustomerAction!,
            CardConfirmation.Pending(id, payment));
    }

    private GatewayResult<CardConfirmation> ReadConfirmation(string confirmationId)
    {
        if (confirmationId is null || !_confirmations.TryGetValue(confirmationId, out var held))
        {
            return GatewayResult<CardConfirmation>.Declined(NotFoundCode);
        }

        return held.State switch
        {
            ConfirmationStates.Pending => GatewayResult<CardConfirmation>.NeedsCustomer(CustomerAction,
                CardConfirmation.Pending(confirmationId, held.Payment)),
            ConfirmationStates.Failed => GatewayResult<CardConfirmation>.Declined(CustomerStepFailedCode),
            _ => GatewayResult<CardConfirmation>.Succeeded(held.Result!)
        };
    }

    private byte[] Sign(long timestamp, string body) =>
        HMACSHA256.HashData(_secret, Encoding.UTF8.GetBytes($"{timestamp}.{body}"));

    private bool Verified(GatewayNotification notification, DateTimeOffset now)
    {
        notification.Headers.TryGetValue(SignatureHeaderName, out var header);
        var parts = (header ?? "").Split(',')
            .Select(part => part.Split('=', 2))
            .Where(part => part.Length == 2)
            .GroupBy(part => part[0], StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First()[1], StringComparer.Ordinal);
        if (!parts.TryGetValue("t", out var t) || !parts.TryGetValue("v1", out var v1) ||
            !long.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out var timestamp) ||
            Math.Abs(now.ToUnixTimeSeconds() - timestamp) > (long)NotificationTolerance.TotalSeconds)
        {
            return false;
        }

        return SignatureComparison.FixedTimeEqualsHex(Sign(timestamp, notification.Body), v1);
    }

    private static NotificationResult Parse(string body)
    {
        JsonObject? json;
        try
        {
            json = JsonNode.Parse(body) as JsonObject;
        }
        catch (JsonException)
        {
            return NotificationResult.Refused;
        }

        if (json is null || Text(json, "id") is not { } id || Text(json, "type") is not { } typeName ||
            Text(json, "object_id") is not { } objectId || json["occurred_at"] is not JsonValue occurred ||
            !occurred.TryGetValue<long>(out var seconds))
        {
            return NotificationResult.Refused;
        }

        if (!Enum.GetNames<GatewayEventTypes>().Contains(typeName, StringComparer.Ordinal))
        {
            return NotificationResult.Ignored;
        }

        try
        {
            return NotificationResult.Accepted(new GatewayEvent(id, Enum.Parse<GatewayEventTypes>(typeName), objectId,
                DateTimeOffset.FromUnixTimeSeconds(seconds), Text(json, "reference"), Text(json, "dispute_id"),
                Outcome(Text(json, "dispute_outcome"))));
        }
        catch (ArgumentException)
        {
            return NotificationResult.Refused;
        }
    }

    private static string? Text(JsonObject json, string name) =>
        json[name] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static GatewayDisputeOutcomes? Outcome(string? text) =>
        text is null ? null : Enum.Parse<GatewayDisputeOutcomes>(text);

    private enum ConfirmationStates
    {
        Pending,
        Complete,
        Failed
    }

    private sealed record Scripted(object? Result, bool ActedButUnknown);

    private sealed record Acted<T>(GatewayResult<T> Result, bool MovedMoney);

    private sealed record Confirmation(
        CardConfirmationRequest Request,
        ConfirmationStates State,
        GatewayPayment? Payment,
        CardConfirmation? Result);
}
