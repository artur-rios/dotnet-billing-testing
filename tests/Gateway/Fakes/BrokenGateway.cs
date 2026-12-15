using System.Text.Json;
using ArturRios.Billing.Gateway;
using Microsoft.Extensions.Logging;

namespace ArturRios.Billing.Testing.Tests.Gateway.Fakes;

/// <summary>A gateway over a <see cref="FakePaymentGateway"/> that breaks one rule of the contract.</summary>
public sealed class BrokenGateway(FakePaymentGateway fake, Breaks breaks, ILogger logger) : ICardGateway, IPixGateway
{
    public string Company => fake.Company;

    public IReadOnlySet<string> Currencies => fake.Currencies;

    public async Task<GatewayResult<bool>> CheckCredentialsAsync(CancellationToken cancellationToken)
    {
        var result = await fake.CheckCredentialsAsync(cancellationToken);
        return breaks == Breaks.AcceptsAnyCredentials ? GatewayResult<bool>.Succeeded(true) : Bend(result);
    }

    public async Task<GatewayResult<CardEntry>> PrepareCardEntryAsync(CardEntryRequest request,
        CancellationToken cancellationToken)
    {
        if (breaks is Breaks.PreparesCardEntryLocally or Breaks.PreparesCardEntryForAnotherCompany)
        {
            var company = breaks == Breaks.PreparesCardEntryLocally ? fake.Company : "another";
            return GatewayRequestValidator.AsResult<CardEntry>(request, fake.Currencies) ??
                   GatewayResult<CardEntry>.Succeeded(new CardEntry { Company = company, ClientKey = "fake_pk_local" });
        }

        await Before(request.Reference, cancellationToken);
        return Bend(await fake.PrepareCardEntryAsync(request, cancellationToken));
    }

    public async Task<GatewayResult<CardConfirmation>> ConfirmCardAsync(CardConfirmationRequest request,
        CancellationToken cancellationToken)
    {
        if (DeclinesBrl(request.Amount))
        {
            return GatewayResult<CardConfirmation>.Declined("brl_refused");
        }

        await Before(request.Reference, cancellationToken);
        var result = await fake.ConfirmCardAsync(
            request with { EntryToken = Token(request.EntryToken), IdempotencyKey = Key(request.IdempotencyKey) },
            cancellationToken);
        return Bend(WithoutCountry(result));
    }

    public async Task<GatewayResult<CardConfirmation>> GetCardConfirmationAsync(string confirmationId,
        CancellationToken cancellationToken)
    {
        var result = await fake.GetCardConfirmationAsync(confirmationId, cancellationToken);
        return breaks switch
        {
            Breaks.ForgetsConfirmations => GatewayResult<CardConfirmation>.Declined("unknown_confirmation"),
            Breaks.UnknownIdsUnavailable when result.Code == FakePaymentGateway.NotFoundCode =>
                GatewayResult<CardConfirmation>.Unavailable(),
            _ => Bend(WithoutCountry(result))
        };
    }

    public async Task<GatewayResult<GatewayPayment>> ChargeSavedMethodAsync(SavedMethodCharge request,
        CancellationToken cancellationToken)
    {
        if (DeclinesBrl(request.Amount))
        {
            return GatewayResult<GatewayPayment>.Declined("brl_refused");
        }

        await Before(request.Reference, cancellationToken);
        var result = await fake.ChargeSavedMethodAsync(
            request with { MethodToken = Token(request.MethodToken), IdempotencyKey = Key(request.IdempotencyKey) },
            cancellationToken);
        return breaks == Breaks.ChargeStepWithoutPayment && result.Outcome == GatewayOutcomes.NeedsCustomer
            ? GatewayResult<GatewayPayment>.NeedsCustomer(result.CustomerAction!)
            : Bend(result);
    }

    public async Task<GatewayResult<PixCharge>> StartPixPaymentAsync(PixChargeRequest request,
        CancellationToken cancellationToken)
    {
        await Before(request.Reference, cancellationToken);
        var result = await fake.StartPixPaymentAsync(request with { IdempotencyKey = Key(request.IdempotencyKey) },
            cancellationToken);
        return breaks == Breaks.ShiftsPixExpiry && result.Value is { } charge
            ? GatewayResult<PixCharge>.Succeeded(charge with { ExpiresAt = charge.ExpiresAt.AddHours(1) })
            : Bend(result);
    }

    public async Task<GatewayResult<GatewayRefund>> RefundAsync(RefundRequest request,
        CancellationToken cancellationToken)
    {
        await Before(request.PaymentId, cancellationToken);
        return Bend(await fake.RefundAsync(request with { IdempotencyKey = Key(request.IdempotencyKey) },
            cancellationToken));
    }

    public async Task<GatewayResult<GatewayPayment>> GetPaymentAsync(string paymentId,
        CancellationToken cancellationToken) => Bend(await fake.GetPaymentAsync(paymentId, cancellationToken));

    public async Task<GatewayResult<GatewayPayment?>> FindPaymentAsync(string reference,
        CancellationToken cancellationToken)
    {
        var result = await fake.FindPaymentAsync(reference, cancellationToken);
        return breaks switch
        {
            Breaks.FindsNothing => GatewayResult<GatewayPayment?>.Succeeded(null),
            Breaks.UnknownReferencesUnavailable when result.Value is null =>
                GatewayResult<GatewayPayment?>.Unavailable(),
            _ => Bend(result)
        };
    }

    public async Task<GatewayResult<SavedMethod>> GetSavedMethodAsync(string methodToken,
        CancellationToken cancellationToken)
    {
        var result = await fake.GetSavedMethodAsync(methodToken, cancellationToken);
        return breaks switch
        {
            Breaks.ReadsAnotherMethod when result.Value is { } method =>
                GatewayResult<SavedMethod>.Succeeded(method with { Token = "pm_another" }),
            Breaks.UnknownIdsUnavailable when result.Code == FakePaymentGateway.NotFoundCode =>
                GatewayResult<SavedMethod>.Unavailable(),
            _ => Bend(result)
        };
    }

    public async Task<GatewayResult<bool>> RemoveSavedMethodAsync(string methodToken,
        CancellationToken cancellationToken)
    {
        var result = await fake.RemoveSavedMethodAsync(methodToken, cancellationToken);
        return breaks == Breaks.RemovesAnything ? GatewayResult<bool>.Succeeded(true) : Bend(result);
    }

    public async Task<NotificationResult> ReadNotificationAsync(GatewayNotification notification, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (breaks == Breaks.CallsStubOnRead)
        {
            await fake.CheckCredentialsAsync(cancellationToken);
        }

        if (breaks == Breaks.CaseSensitiveHeaders &&
            !notification.Headers.Keys.Contains(FakePaymentGateway.SignatureHeaderName, StringComparer.Ordinal))
        {
            return NotificationResult.Refused;
        }

        if (breaks is Breaks.IgnoresGarbage or Breaks.ThrowsOnGarbage && !IsJson(notification.Body))
        {
            return breaks == Breaks.IgnoresGarbage
                ? NotificationResult.Ignored
                : throw new JsonException("The body is not JSON.");
        }

        if (breaks == Breaks.IgnoresSignature)
        {
            notification = fake.SignedBody(notification.Body, now);
        }

        var result = await fake.ReadNotificationAsync(notification, now, cancellationToken);
        if (breaks == Breaks.WideTolerance && result.Outcome == NotificationOutcomes.Refused)
        {
            foreach (var shifted in new[] { now.AddSeconds(2), now.AddSeconds(-2) })
            {
                var again = await fake.ReadNotificationAsync(notification, shifted, cancellationToken);
                if (again.Outcome == NotificationOutcomes.Accepted)
                {
                    return again;
                }
            }
        }

        if (breaks == Breaks.RefusesUnmapped && result.Outcome == NotificationOutcomes.Ignored)
        {
            return NotificationResult.Refused;
        }

        return result.Event is { } read ? NotificationResult.Accepted(Bend(read)) : result;
    }

    private GatewayEvent Bend(GatewayEvent read) => breaks switch
    {
        Breaks.NewEventIds => new GatewayEvent($"evt_{Guid.NewGuid():N}", read.Type, read.ObjectId, read.OccurredAt,
            read.Reference, read.DisputeId, read.DisputeOutcome),
        Breaks.WrongType when read.Type == GatewayEventTypes.RefundSucceeded => new GatewayEvent(read.EventId,
            GatewayEventTypes.PaymentSucceeded, read.ObjectId, read.OccurredAt, read.Reference),
        Breaks.DropsReference => new GatewayEvent(read.EventId, read.Type, read.ObjectId, read.OccurredAt, null,
            read.DisputeId, read.DisputeOutcome),
        Breaks.SwapsDisputeId when read.DisputeId is not null => new GatewayEvent(read.EventId, read.Type,
            read.ObjectId, read.OccurredAt, read.Reference, "dp_other", read.DisputeOutcome),
        Breaks.FlipsDisputeOutcome when read.DisputeOutcome is { } outcome => new GatewayEvent(read.EventId,
            read.Type, read.ObjectId, read.OccurredAt, read.Reference, read.DisputeId,
            outcome == GatewayDisputeOutcomes.Won ? GatewayDisputeOutcomes.Lost : GatewayDisputeOutcomes.Won),
        Breaks.MisnamesConfirmation when read.Type == GatewayEventTypes.MethodSaved => new GatewayEvent(read.EventId,
            read.Type, "pm_instead_of_the_confirmation", read.OccurredAt, read.Reference),
        _ => read
    };

    private static bool IsJson(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private async Task Before(string reference, CancellationToken cancellationToken)
    {
        if (breaks == Breaks.CallsBeforeValidating)
        {
            await fake.CheckCredentialsAsync(cancellationToken);
        }

        if (breaks == Breaks.LogsReferences)
        {
            logger.LogInformation("Calling the company for {Reference}", reference);
        }
    }

    private bool DeclinesBrl(Money amount) => breaks == Breaks.DeclinesBrl && amount.CurrencyCode == "BRL";

    private string Token(string token) => breaks switch
    {
        Breaks.ChargesBrazilianCards => $"{token}_unknown",
        Breaks.SkipsValidation when token.Length == 0 => "kit_filled",
        _ => token
    };

    private string Key(string key) => breaks == Breaks.RewritesKeys && key.Length > 0 ? $"{key}-rewritten" : key;

    private GatewayResult<CardConfirmation> WithoutCountry(GatewayResult<CardConfirmation> result) =>
        breaks == Breaks.MethodWithoutCountry && result.Value is { Method: { } method } confirmation
            ? GatewayResult<CardConfirmation>.Succeeded(CardConfirmation.Complete(confirmation.ConfirmationId,
                confirmation.Payment is null ? CardEntryModes.Save : CardEntryModes.PayAndSave,
                confirmation.Payment, method with { IssuerCountry = null }))
            : result;

    private GatewayResult<T> Bend<T>(GatewayResult<T> result) => (breaks, result.Outcome) switch
    {
        (Breaks.DeclinedAsUnavailable, GatewayOutcomes.Declined) => GatewayResult<T>.Unavailable(),
        (Breaks.MislabelsMismatch, GatewayOutcomes.Declined)
            when result.Code == GatewayErrorCodes.CardCurrencyMismatch => GatewayResult<T>.Declined("card_declined"),
        (Breaks.FailureAsDeclined, GatewayOutcomes.Unavailable) => GatewayResult<T>.Declined("company_failure"),
        (Breaks.NeedsCustomerAsUnavailable, GatewayOutcomes.NeedsCustomer) => GatewayResult<T>.Unavailable(),
        (Breaks.ThrowsOnFailure, GatewayOutcomes.Unavailable) => throw new HttpRequestException("The company failed."),
        (Breaks.OutcomeKnownOnFailure, GatewayOutcomes.Unavailable) =>
            GatewayResult<T>.Unavailable(outcomeUnknown: false),
        (Breaks.SuccessWithoutValue, GatewayOutcomes.Succeeded) => GatewayResult<T>.Succeeded(default!),
        _ => result
    };
}

/// <summary>A gateway over a <see cref="FakePaymentGateway"/> that implements no method interface.</summary>
public abstract class DelegatingGateway(FakePaymentGateway fake) : IPaymentGateway
{
    protected FakePaymentGateway Fake => fake;

    public string Company => fake.Company;

    public IReadOnlySet<string> Currencies => fake.Currencies;

    public Task<GatewayResult<bool>> CheckCredentialsAsync(CancellationToken cancellationToken) =>
        fake.CheckCredentialsAsync(cancellationToken);

    public Task<GatewayResult<GatewayPayment>> ChargeSavedMethodAsync(SavedMethodCharge request,
        CancellationToken cancellationToken) => fake.ChargeSavedMethodAsync(request, cancellationToken);

    public Task<GatewayResult<GatewayRefund>> RefundAsync(RefundRequest request, CancellationToken cancellationToken) =>
        fake.RefundAsync(request, cancellationToken);

    public Task<GatewayResult<GatewayPayment>> GetPaymentAsync(string paymentId,
        CancellationToken cancellationToken) => fake.GetPaymentAsync(paymentId, cancellationToken);

    public Task<GatewayResult<GatewayPayment?>> FindPaymentAsync(string reference,
        CancellationToken cancellationToken) => fake.FindPaymentAsync(reference, cancellationToken);

    public Task<GatewayResult<SavedMethod>> GetSavedMethodAsync(string methodToken,
        CancellationToken cancellationToken) => fake.GetSavedMethodAsync(methodToken, cancellationToken);

    public Task<GatewayResult<bool>> RemoveSavedMethodAsync(string methodToken,
        CancellationToken cancellationToken) => fake.RemoveSavedMethodAsync(methodToken, cancellationToken);

    public Task<NotificationResult> ReadNotificationAsync(GatewayNotification notification, DateTimeOffset now,
        CancellationToken cancellationToken) => fake.ReadNotificationAsync(notification, now, cancellationToken);
}

public sealed class CardOnlyGateway(FakePaymentGateway fake) : DelegatingGateway(fake), ICardGateway
{
    public Task<GatewayResult<CardEntry>> PrepareCardEntryAsync(CardEntryRequest request,
        CancellationToken cancellationToken) => Fake.PrepareCardEntryAsync(request, cancellationToken);

    public Task<GatewayResult<CardConfirmation>> ConfirmCardAsync(CardConfirmationRequest request,
        CancellationToken cancellationToken) => Fake.ConfirmCardAsync(request, cancellationToken);

    public Task<GatewayResult<CardConfirmation>> GetCardConfirmationAsync(string confirmationId,
        CancellationToken cancellationToken) => Fake.GetCardConfirmationAsync(confirmationId, cancellationToken);
}

public sealed class PixOnlyGateway(FakePaymentGateway fake) : DelegatingGateway(fake), IPixGateway
{
    public Task<GatewayResult<PixCharge>> StartPixPaymentAsync(PixChargeRequest request,
        CancellationToken cancellationToken) => Fake.StartPixPaymentAsync(request, cancellationToken);
}
