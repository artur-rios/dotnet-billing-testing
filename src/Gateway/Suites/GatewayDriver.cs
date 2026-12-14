using System.Diagnostics;
using ArturRios.Billing.Gateway;
using Xunit.Sdk;

namespace ArturRios.Billing.Testing;

/// <summary>A gateway result of any value type, as the checks compare and report it.</summary>
internal sealed record GatewayAnswer(
    GatewayOutcomes Outcome,
    object? Value,
    string? Code,
    string? CustomerAction,
    bool OutcomeUnknown)
{
    public static GatewayAnswer Of<T>(GatewayResult<T> result) => new(result.Outcome, result.Value, result.Code,
        result.CustomerAction, result.OutcomeUnknown);

    public override string ToString() => Outcome switch
    {
        GatewayOutcomes.Succeeded => $"Succeeded with {Value ?? "no value"}",
        GatewayOutcomes.Declined => $"Declined with {Code}",
        GatewayOutcomes.NeedsCustomer =>
            $"NeedsCustomer with {(string.IsNullOrWhiteSpace(CustomerAction) ? "no customer action" : "a customer action")} and {Value ?? "no value"}",
        _ => $"Unavailable with OutcomeUnknown {(OutcomeUnknown ? "true" : "false")}"
    };
}

/// <summary>
/// Drives the gateway under test for one check: makes the kit's requests, with tokens, keys and references unique to
/// the check, programs the stub just before each call, and turns each answer into a <see cref="GatewayAnswer"/>,
/// failing the check, under core BR-30, when the gateway throws.
/// </summary>
internal sealed class GatewayDriver
{
    public const long KitAmount = 1990;

    private readonly GatewayCheckContext _check;
    private readonly string _suffix;
    private int _next;

    public GatewayDriver(GatewayCheckContext check)
    {
        _check = check;
        _suffix = check.Prefix[4..].ToLowerInvariant();
        var currencies = check.Capabilities.Currencies;
        HomeCurrency = currencies.Contains(PixCurrency) ? PixCurrency : currencies.Order(StringComparer.Ordinal).First();
        Unsupported = new[] { "XTS", "XXX" }.First(code => !currencies.Contains(code));
        var interfaces = check.Capabilities.MethodInterfaces;
        HasCard = interfaces.Contains(GatewayMethodInterfaces.Card);
        HasPix = interfaces.Contains(GatewayMethodInterfaces.Pix);
        Operations =
        [
            GatewayOperations.CheckCredentials,
            .. HasCard
                ? new[]
                {
                    GatewayOperations.PrepareCardEntry, GatewayOperations.ConfirmCard,
                    GatewayOperations.GetCardConfirmation
                }
                : [],
            GatewayOperations.ChargeSavedMethod,
            .. HasPix ? new[] { GatewayOperations.StartPixPayment } : [],
            GatewayOperations.Refund, GatewayOperations.GetPayment, GatewayOperations.FindPayment,
            GatewayOperations.GetSavedMethod, GatewayOperations.RemoveSavedMethod
        ];
        StubbedOperations = check.Capabilities.PreparesCardEntryLocally
            ? [.. Operations.Where(operation => operation != GatewayOperations.PrepareCardEntry)]
            : Operations;
    }

    public const string PixCurrency = "BRL";

    /// <summary>The currency the kit charges in: BRL when declared, else the first declared currency.</summary>
    public string HomeCurrency { get; }

    /// <summary>A currency the declaration does not list.</summary>
    public string Unsupported { get; }

    public bool HasCard { get; }

    public bool HasPix { get; }

    /// <summary>The operations the declared interfaces offer, notifications aside.</summary>
    public IReadOnlyList<GatewayOperations> Operations { get; }

    /// <summary>
    /// The operations whose answers come from the company: <see cref="Operations"/>, without card entry when the
    /// declaration says the package prepares it without calling the company.
    /// </summary>
    public IReadOnlyList<GatewayOperations> StubbedOperations { get; }

    /// <summary>Every token, key and reference the kit made, with its kind.</summary>
    public List<(string Kind, string Value)> Used { get; } = [];

    public IPaymentGatewayStub Stub => _check.Stub;

    public ICardGateway Card => _check.Gateway as ICardGateway ?? throw CheckLifecycle.Failure(
        GatewayRules.MethodInterfaces, "the gateway to implement ICardGateway, as declared", "it does not");

    public IPixGateway Pix => _check.Gateway as IPixGateway ?? throw CheckLifecycle.Failure(
        GatewayRules.MethodInterfaces, "the gateway to implement IPixGateway, as declared", "it does not");

    public string Next(string kind)
    {
        var value = $"kit_{kind}_{_suffix}_{++_next}";
        Used.Add((kind, value));
        return value;
    }

    public Money Amount(string? currency = null) => new(KitAmount, currency ?? HomeCurrency);

    public CardEntryRequest Entry() => new()
    {
        Amount = Amount(),
        Mode = CardEntryModes.Pay,
        Reference = Next("reference"),
        CustomerToken = Next("customer")
    };

    public CardConfirmationRequest Confirmation(CardEntryModes mode, string? entryToken = null,
        string? currency = null) => new()
        {
            EntryToken = entryToken ?? Next("entry"),
            Amount = mode == CardEntryModes.Save ? new Money(0, currency ?? HomeCurrency) : Amount(currency),
            Mode = mode,
            Reference = Next("reference"),
            IdempotencyKey = Next("key"),
            CustomerToken = Next("customer")
        };

    public SavedMethodCharge Charge(string? methodToken = null, string? currency = null) => new()
    {
        MethodToken = methodToken ?? Next("method"),
        CustomerToken = Next("customer"),
        Amount = Amount(currency),
        Reference = Next("reference"),
        IdempotencyKey = Next("key")
    };

    public PixChargeRequest PixCharge() => new()
    {
        Amount = new Money(KitAmount, PixCurrency),
        Reference = Next("reference"),
        ExpiresAt = _check.Clock.GetUtcNow().AddMinutes(30),
        IdempotencyKey = Next("key")
    };

    public RefundRequest Refund() => new()
    {
        PaymentId = Next("payment"),
        Amount = Amount(),
        IdempotencyKey = Next("key")
    };

    /// <summary>The calls the stub received after <paramref name="mark"/> calls.</summary>
    public IReadOnlyList<GatewayStubCall> Since(int mark) => [.. Stub.Calls.Skip(mark)];

    /// <summary>Calls the gateway, failing the check under core BR-30 when it throws.</summary>
    public async Task<GatewayAnswer> CallAsync<T>(GatewayOperations operation, Func<Task<GatewayResult<T>>> call)
    {
        try
        {
            return GatewayAnswer.Of(await call());
        }
        catch (Exception exception) when (exception is not FailException)
        {
            throw CheckLifecycle.Failure(GatewayRules.Result, $"{operation} to answer a gateway result",
                $"it threw {exception.GetType().Name}: {exception.Message}");
        }
    }

    /// <summary>
    /// Runs one operation with the stub programmed to <paramref name="answer"/>: a read first makes what it reads (a
    /// pending confirmation, a charged payment), then the stub is programmed and the operation called.
    /// </summary>
    public async Task<GatewayAnswer> RunAsync(GatewayOperations operation, GatewayStubAnswer answer,
        CardEntryModes mode = CardEntryModes.Pay)
    {
        var token = _check.CancellationToken;
        Func<Task<GatewayAnswer>> call;
        switch (operation)
        {
            case GatewayOperations.CheckCredentials:
                call = () => CallAsync(operation, () => _check.Gateway.CheckCredentialsAsync(token));
                break;
            case GatewayOperations.PrepareCardEntry:
                var entry = Entry();
                call = () => CallAsync(operation, () => Card.PrepareCardEntryAsync(entry, token));
                break;
            case GatewayOperations.ConfirmCard:
                var confirmation = Confirmation(mode);
                call = () => CallAsync(operation, () => Card.ConfirmCardAsync(confirmation, token));
                break;
            case GatewayOperations.GetCardConfirmation:
                var confirmationId = await PendingAsync(mode);
                call = () => CallAsync(operation, () => Card.GetCardConfirmationAsync(confirmationId, token));
                break;
            case GatewayOperations.ChargeSavedMethod:
                var charge = Charge();
                call = () => CallAsync(operation, () => _check.Gateway.ChargeSavedMethodAsync(charge, token));
                break;
            case GatewayOperations.StartPixPayment:
                var pix = PixCharge();
                call = () => CallAsync(operation, () => Pix.StartPixPaymentAsync(pix, token));
                break;
            case GatewayOperations.Refund:
                var refund = Refund();
                call = () => CallAsync(operation, () => _check.Gateway.RefundAsync(refund, token));
                break;
            case GatewayOperations.GetPayment:
                var (paymentId, _) = await ChargedAsync();
                call = () => CallAsync(operation, () => _check.Gateway.GetPaymentAsync(paymentId, token));
                break;
            case GatewayOperations.FindPayment:
                var (_, reference) = await ChargedAsync();
                call = () => CallAsync(operation, () => _check.Gateway.FindPaymentAsync(reference, token));
                break;
            case GatewayOperations.GetSavedMethod:
                var read = Next("method");
                call = () => CallAsync(operation, () => _check.Gateway.GetSavedMethodAsync(read, token));
                break;
            case GatewayOperations.RemoveSavedMethod:
                var method = Next("method");
                call = () => CallAsync(operation, () => _check.Gateway.RemoveSavedMethodAsync(method, token));
                break;
            default:
                throw new UnreachableException($"{operation} is not driven through the stub.");
        }

        Stub.Answer(operation, answer);
        return await call();
    }

    /// <summary>Confirms a card the stub asks a customer step for, and answers the pending confirmation's id.</summary>
    public async Task<string> PendingAsync(CardEntryModes mode)
    {
        Stub.Answer(GatewayOperations.ConfirmCard, GatewayStubAnswer.NeedsCustomer());
        var request = Confirmation(mode);
        var answer = await CallAsync(GatewayOperations.ConfirmCard,
            () => Card.ConfirmCardAsync(request, _check.CancellationToken));
        return answer is { Outcome: GatewayOutcomes.NeedsCustomer, Value: CardConfirmation { ConfirmationId: { } id } }
            ? id
            : throw CheckLifecycle.Failure(GatewayRules.CustomerStep,
                $"ConfirmCard in {mode} mode to answer NeedsCustomer with a pending confirmation when the stub asks for a customer step",
                $"it answered {answer}");
    }

    /// <summary>Charges a saved method the stub accepts, and answers the payment's id and the charge's reference.</summary>
    public async Task<(string PaymentId, string Reference)> ChargedAsync()
    {
        Stub.Answer(GatewayOperations.ChargeSavedMethod, GatewayStubAnswer.Succeeded());
        var request = Charge();
        var answer = await CallAsync(GatewayOperations.ChargeSavedMethod,
            () => _check.Gateway.ChargeSavedMethodAsync(request, _check.CancellationToken));
        return answer is { Outcome: GatewayOutcomes.Succeeded, Value: GatewayPayment payment }
            ? (payment.PaymentId, request.Reference)
            : throw CheckLifecycle.Failure(GatewayRules.Result,
                "ChargeSavedMethod to answer Succeeded with its payment when the stub succeeds",
                $"it answered {answer}");
    }

    /// <summary>What a complete confirmation in <paramref name="mode"/> lacks or carries wrongly, if anything.</summary>
    public static string? ModeFault(CardEntryModes mode, GatewayAnswer answer)
    {
        if (answer is not { Outcome: GatewayOutcomes.Succeeded, Value: CardConfirmation confirmation })
        {
            return $"it answered {answer}";
        }

        var (pays, saves) = (mode != CardEntryModes.Save, mode != CardEntryModes.Pay);
        if (pays != confirmation.Payment is not null)
        {
            return pays ? "it carries no payment" : "it carries a payment";
        }

        if (saves != confirmation.Method is not null)
        {
            return saves ? "it carries no saved method" : "it carries a saved method";
        }

        return confirmation.Method is { IssuerCountry: null } ? "its saved method has no issuing country" : null;
    }
}
