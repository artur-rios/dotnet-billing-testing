using System.Text.Json.Nodes;
using ArturRios.Billing.Gateway;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ArturRios.Billing.Testing.Tests.Gateway.Fakes;

/// <summary>
/// The stub of a <see cref="FakePaymentGateway"/>: it turns each neutral answer into the fake's script, as a package's
/// stub turns it into its company's wire format, and reports the calls that reached the "company".
/// </summary>
/// <remarks>
/// An answer the fake gives with nothing scripted (a succeeded confirmation, a held payment, a pending confirmation)
/// is left to the fake, so it holds only when the kit answers each call just before making it, as the suites do.
/// </remarks>
public sealed class FakeGatewayStub(FakePaymentGateway fake) : IPaymentGatewayStub
{
    private const string CustomerAction = "https://fake.invalid/kit-step";

    private static readonly HashSet<GatewayOperations> MoneyMoving =
    [
        GatewayOperations.ConfirmCard, GatewayOperations.ChargeSavedMethod, GatewayOperations.StartPixPayment,
        GatewayOperations.Refund
    ];

    public IReadOnlyList<GatewayStubCall> Calls =>
    [
        .. fake.Calls.Where(call => call.ReachedCompany).Select(call => new GatewayStubCall(call.Operation)
        {
            IdempotencyKey = call.IdempotencyKey, MovedMoney = call.MovedMoney
        })
    ];

    public void SetIssuerCountry(string token, string country) => fake.SetIssuerCountry(token, country);

    public string NotificationBody(StubNotification notification) => new JsonObject
    {
        ["id"] = notification.EventId,
        ["type"] = notification.Kind,
        ["object_id"] = notification.ObjectId,
        ["reference"] = notification.Reference,
        ["dispute_id"] = notification.DisputeId,
        ["dispute_outcome"] = notification.DisputeOutcome?.ToString(),
        ["occurred_at"] = notification.OccurredAt.ToUnixTimeSeconds()
    }.ToJsonString();

    public void Answer(GatewayOperations operation, GatewayStubAnswer answer)
    {
        switch (answer.Kind)
        {
            case GatewayStubAnswerKinds.Succeeded when operation is GatewayOperations.CheckCredentials
                or GatewayOperations.RemoveSavedMethod:
                Script(operation, new Scripted(GatewayOutcomes.Succeeded, true));
                break;
            case GatewayStubAnswerKinds.Succeeded when operation is GatewayOperations.GetCardConfirmation:
                fake.CompletePendingSteps(succeeded: true);
                break;
            case GatewayStubAnswerKinds.Succeeded when operation is GatewayOperations.GetSavedMethod:
                fake.HoldNextReadMethod();
                break;
            case GatewayStubAnswerKinds.Succeeded:
            case GatewayStubAnswerKinds.NeedsCustomer when operation is GatewayOperations.GetCardConfirmation:
                break;
            case GatewayStubAnswerKinds.Declined:
                Script(operation, new Scripted(GatewayOutcomes.Declined, Code: answer.Code));
                break;
            case GatewayStubAnswerKinds.NeedsCustomer:
                Script(operation, new Scripted(GatewayOutcomes.NeedsCustomer));
                break;
            case GatewayStubAnswerKinds.NotFound when operation is GatewayOperations.FindPayment:
                Script(operation, new Scripted(GatewayOutcomes.Succeeded));
                break;
            case GatewayStubAnswerKinds.NotFound when operation is GatewayOperations.RemoveSavedMethod:
                Script(operation, new Scripted(GatewayOutcomes.Succeeded, false));
                break;
            case GatewayStubAnswerKinds.NotFound:
                Script(operation, new Scripted(GatewayOutcomes.Declined, Code: FakePaymentGateway.NotFoundCode));
                break;
            case GatewayStubAnswerKinds.ServerError or GatewayStubAnswerKinds.Timeout
                when MoneyMoving.Contains(operation):
                fake.ScriptActedButUnknown(operation);
                break;
            case GatewayStubAnswerKinds.NetworkFailure:
                Script(operation, new Scripted(GatewayOutcomes.Unavailable, Unknown: false));
                break;
            default:
                Script(operation, new Scripted(GatewayOutcomes.Unavailable));
                break;
        }
    }

    private void Script(GatewayOperations operation, Scripted scripted)
    {
        switch (operation)
        {
            case GatewayOperations.CheckCredentials or GatewayOperations.RemoveSavedMethod:
                fake.Script(operation, Make<bool>(scripted));
                break;
            case GatewayOperations.PrepareCardEntry:
                fake.Script(operation, Make<CardEntry>(scripted));
                break;
            case GatewayOperations.ConfirmCard or GatewayOperations.GetCardConfirmation:
                fake.Script(operation, Make<CardConfirmation>(scripted));
                break;
            case GatewayOperations.StartPixPayment:
                fake.Script(operation, Make<PixCharge>(scripted));
                break;
            case GatewayOperations.Refund:
                fake.Script(operation, Make<GatewayRefund>(scripted));
                break;
            case GatewayOperations.FindPayment:
                fake.Script(operation, Make<GatewayPayment?>(scripted));
                break;
            case GatewayOperations.GetSavedMethod:
                fake.Script(operation, Make<SavedMethod>(scripted));
                break;
            default:
                fake.Script(operation, Make<GatewayPayment>(scripted));
                break;
        }
    }

    private static GatewayResult<T> Make<T>(Scripted scripted) => scripted.Outcome switch
    {
        GatewayOutcomes.Succeeded => GatewayResult<T>.Succeeded((T)scripted.Value!),
        GatewayOutcomes.Declined => GatewayResult<T>.Declined(scripted.Code!),
        GatewayOutcomes.NeedsCustomer => GatewayResult<T>.NeedsCustomer(CustomerAction),
        _ => GatewayResult<T>.Unavailable("The company failed.", scripted.Unknown)
    };

    private sealed record Scripted(GatewayOutcomes Outcome, object? Value = null, string? Code = null,
        bool Unknown = true);
}

/// <summary>How a rule-breaking gateway breaks the contract.</summary>
public enum Breaks
{
    None,
    PreparesCardEntryLocally,
    PreparesCardEntryForAnotherCompany,
    DeclinedAsUnavailable,
    FailureAsDeclined,
    NeedsCustomerAsUnavailable,
    ThrowsOnFailure,
    SuccessWithoutValue,
    MethodWithoutCountry,
    ChargesBrazilianCards,
    CallsBeforeValidating,
    RewritesKeys,
    RemovesAnything,
    ReadsAnotherMethod,
    AcceptsAnyCredentials,
    ShiftsPixExpiry,
    LogsReferences,
    OutcomeKnownOnFailure,
    ForgetsConfirmations,
    FindsNothing,
    IgnoresSignature,
    WideTolerance,
    IgnoresGarbage,
    ThrowsOnGarbage,
    RefusesUnmapped,
    CaseSensitiveHeaders,
    NewEventIds,
    CallsStubOnRead,
    WrongType,
    DropsReference,
    SwapsDisputeId,
    FlipsDisputeOutcome,
    MisnamesConfirmation,
    ChargeStepWithoutPayment,
    SkipsValidation,
    UnknownIdsUnavailable,
    UnknownReferencesUnavailable,
    MislabelsMismatch,
    DeclinesBrl
}

/// <summary>
/// A conforming fixture over a <see cref="FakePaymentGateway"/>, card and Pix, in BRL and USD, which the rule-breaking
/// and partial fixtures below change through its virtual members.
/// </summary>
public class FakeGatewayFixture : IPaymentGatewayFixture
{
    public FakeGatewayFixture()
    {
        Factory = MakeFactory();
        Fake = (FakePaymentGateway)new FakePaymentGatewayFactory(Company, DeclaredCurrencies)
            .Create(Credentials).Value!;
        FakeStub = new FakeGatewayStub(Fake);
    }

    public FakePaymentGateway Fake { get; }

    public FakeGatewayStub FakeStub { get; }

    public virtual IReadOnlyDictionary<string, string> Credentials { get; } =
        new Dictionary<string, string> { ["account"] = $"acct_{Guid.NewGuid():N}" };

    public string NotificationSecret { get; } = $"whsec_{Guid.NewGuid():N}";

    public IPaymentGatewayStub Stub => FakeStub;

    public IWebhookSigner Signer => new FakeGatewaySigner(Fake);

    public GatewayCapabilities Capabilities => new()
    {
        Company = Company,
        Currencies = new HashSet<string>(DeclaredCurrencies),
        MethodInterfaces = Interfaces,
        PassesIdempotencyKeys = PassesKeys,
        NotificationTolerance = FakePaymentGateway.NotificationTolerance,
        NotificationKinds = Kinds,
        UnmappedKind = "AccountUpdated",
        VerifiesByReadingBack = ReadsBack,
        PreparesCardEntryLocally = PreparesLocally
    };

    protected virtual IReadOnlyList<DocumentedNotificationKind> Kinds =>
        [.. Enum.GetValues<GatewayEventTypes>().Select(type => new DocumentedNotificationKind(type.ToString(), type))];

    protected virtual bool ReadsBack => false;

    protected virtual bool PreparesLocally => false;

    protected IPaymentGatewayFactory Factory { get; }

    protected virtual string Company => "fake";

    protected virtual string[] DeclaredCurrencies => ["BRL", "USD"];

    protected virtual IReadOnlySet<GatewayMethodInterfaces> Interfaces =>
        new HashSet<GatewayMethodInterfaces> { GatewayMethodInterfaces.Card, GatewayMethodInterfaces.Pix };

    protected virtual bool PassesKeys => true;

    protected virtual Breaks Breaks => Breaks.None;

    public virtual IReadOnlyDictionary<string, string> Settings(string prefix) => new Dictionary<string, string>
    {
        [$"{prefix}_FAKE_ACCOUNT"] = Credentials["account"],
        [$"{prefix}_FAKE_SECRET_KEY"] = $"sk_fake_{Guid.NewGuid():N}"
    };

    public virtual void Register(IServiceCollection services, Func<string, string?> read, string prefix)
    {
        var settings = new PrefixedSettings(read, prefix);
        settings.Required("FAKE_ACCOUNT");
        settings.Required("FAKE_SECRET_KEY");
        RegisterFactory(services);
        services.AddSingleton(provider => Wrap(provider.GetRequiredService<ILogger<BrokenGateway>>()));
    }

    protected virtual IPaymentGatewayFactory MakeFactory() => new FakePaymentGatewayFactory(Company, DeclaredCurrencies);

    protected virtual void RegisterFactory(IServiceCollection services) => services.AddSingleton<IPaymentGatewayFactory>(new StubbedFactory(Factory, Fake));

    protected virtual IPaymentGateway Wrap(ILogger logger) =>
        Breaks == Breaks.None ? Fake : new BrokenGateway(Fake, Breaks, logger);

    /// <summary>The fake's own factory, answering for the fixture's account with the stubbed fake.</summary>
    protected sealed class StubbedFactory(IPaymentGatewayFactory factory, FakePaymentGateway fake)
        : IPaymentGatewayFactory
    {
        public string Company => factory.Company;

        public IReadOnlyList<GatewayCredentialField> CredentialFields => factory.CredentialFields;

        public GatewayResult<IPaymentGateway> Create(IReadOnlyDictionary<string, string> credentials)
        {
            var created = factory.Create(credentials);
            return created.Outcome == GatewayOutcomes.Succeeded
                ? GatewayResult<IPaymentGateway>.Succeeded(fake)
                : created;
        }
    }
}

/// <summary>Card only, in BRL only, passing no idempotency key: the Pix, Brazilian-card and key checks skip.</summary>
public sealed class CardOnlyGatewayFixture : FakeGatewayFixture
{
    protected override string[] DeclaredCurrencies => ["BRL"];

    protected override IReadOnlySet<GatewayMethodInterfaces> Interfaces =>
        new HashSet<GatewayMethodInterfaces> { GatewayMethodInterfaces.Card };

    protected override bool PassesKeys => false;

    protected override IPaymentGateway Wrap(ILogger logger) => new CardOnlyGateway(Fake);
}

/// <summary>Pix only: the card checks skip.</summary>
public sealed class PixOnlyGatewayFixture : FakeGatewayFixture
{
    protected override IReadOnlySet<GatewayMethodInterfaces> Interfaces =>
        new HashSet<GatewayMethodInterfaces> { GatewayMethodInterfaces.Pix };

    protected override IPaymentGateway Wrap(ILogger logger) => new PixOnlyGateway(Fake);
}

public sealed class DeclinedAsUnavailableFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.DeclinedAsUnavailable;
}

public sealed class FailureAsDeclinedFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.FailureAsDeclined;
}

public sealed class NeedsCustomerAsUnavailableFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.NeedsCustomerAsUnavailable;
}

public sealed class ThrowsOnFailureFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.ThrowsOnFailure;
}

public sealed class SuccessWithoutValueFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.SuccessWithoutValue;
}

public sealed class MethodWithoutCountryFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.MethodWithoutCountry;
}

public sealed class ChargesBrazilianCardsFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.ChargesBrazilianCards;
}

public sealed class CallsBeforeValidatingFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.CallsBeforeValidating;
}

public sealed class RewritesKeysFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.RewritesKeys;
}

public sealed class RemovesAnythingFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.RemovesAnything;
}

public sealed class ReadsAnotherMethodFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.ReadsAnotherMethod;
}

public sealed class AcceptsAnyCredentialsFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.AcceptsAnyCredentials;
}

public sealed class ShiftsPixExpiryFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.ShiftsPixExpiry;
}

public sealed class LogsReferencesFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.LogsReferences;
}

public sealed class OutcomeKnownOnFailureFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.OutcomeKnownOnFailure;
}

public sealed class ForgetsConfirmationsFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.ForgetsConfirmations;
}

public sealed class FindsNothingFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.FindsNothing;
}

public sealed class ChargeStepWithoutPaymentFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.ChargeStepWithoutPayment;
}

public sealed class SkipsValidationFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.SkipsValidation;
}

public sealed class UnknownIdsUnavailableFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.UnknownIdsUnavailable;
}

public sealed class UnknownReferencesUnavailableFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.UnknownReferencesUnavailable;
}

public sealed class MislabelsMismatchFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.MislabelsMismatch;
}

public sealed class DeclinesBrlFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.DeclinesBrl;
}

/// <summary>Declares card and Pix, but implements Pix only.</summary>
public sealed class MissingCardFixture : FakeGatewayFixture
{
    protected override IPaymentGateway Wrap(ILogger logger) => new PixOnlyGateway(Fake);
}

/// <summary>Its factory calls the company before refusing a missing field.</summary>
public sealed class CallingFactoryFixture : FakeGatewayFixture
{
    protected override void RegisterFactory(IServiceCollection services) =>
        services.AddSingleton<IPaymentGatewayFactory>(new LooseFactory(Factory, credentials =>
        {
            if (credentials.TryGetValue("account", out var account) && account.Length > 0)
            {
                return GatewayResult<IPaymentGateway>.Succeeded(Fake);
            }

            Fake.CheckCredentialsAsync(CancellationToken.None).GetAwaiter().GetResult();
            return GatewayResult<IPaymentGateway>.Declined(GatewayErrorCodes.CredentialsInvalid, "account is missing");
        }));
}

/// <summary>Signs as a <see cref="FakePaymentGateway"/> does, with its own secret.</summary>
public sealed class FakeGatewaySigner(FakePaymentGateway fake) : IWebhookSigner
{
    public string SignatureHeaderName => FakePaymentGateway.SignatureHeaderName;

    public IReadOnlyDictionary<string, string> Sign(string body, DateTimeOffset at) => fake.SignedBody(body, at).Headers;
}

public sealed class IgnoresSignatureFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.IgnoresSignature;
}

public sealed class WideToleranceFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.WideTolerance;
}

public sealed class IgnoresGarbageFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.IgnoresGarbage;
}

public sealed class ThrowsOnGarbageFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.ThrowsOnGarbage;
}

public sealed class RefusesUnmappedFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.RefusesUnmapped;
}

public sealed class CaseSensitiveHeadersFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.CaseSensitiveHeaders;
}

public sealed class NewEventIdsFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.NewEventIds;
}

public sealed class CallsStubOnReadFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.CallsStubOnRead;
}

/// <summary>Calls the company to read a notification, as its declaration says it may.</summary>
public sealed class ReadsBackFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.CallsStubOnRead;

    protected override bool ReadsBack => true;
}

/// <summary>Prepares card entry without calling the stub, and declares it.</summary>
public sealed class LocalCardEntryFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.PreparesCardEntryLocally;

    protected override bool PreparesLocally => true;
}

/// <summary>Prepares card entry without calling the stub, and does not declare it.</summary>
public sealed class UndeclaredLocalCardEntryFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.PreparesCardEntryLocally;
}

/// <summary>Prepares card entry without calling the stub, as declared, but for another company.</summary>
public sealed class LocalCardEntryForAnotherCompanyFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.PreparesCardEntryForAnotherCompany;

    protected override bool PreparesLocally => true;
}

/// <summary>Declares card entry prepared without calling the company, yet calls the stub for it.</summary>
public sealed class CallingCardEntryFixture : FakeGatewayFixture
{
    protected override bool PreparesLocally => true;
}

public sealed class WrongTypeFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.WrongType;
}

public sealed class DropsReferenceFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.DropsReference;
}

public sealed class SwapsDisputeIdFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.SwapsDisputeId;
}

public sealed class FlipsDisputeOutcomeFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.FlipsDisputeOutcome;
}

public sealed class MisnamesConfirmationFixture : FakeGatewayFixture
{
    protected override Breaks Breaks => Breaks.MisnamesConfirmation;
}

/// <summary>Declares one notification kind, neither a dispute nor a card-saving one.</summary>
public sealed class FewKindsFixture : FakeGatewayFixture
{
    protected override IReadOnlyList<DocumentedNotificationKind> Kinds =>
        [new("PaymentSucceeded", GatewayEventTypes.PaymentSucceeded)];
}

/// <summary>Declares card and Pix, but implements cards only.</summary>
public sealed class UndeclaredInterfaceFixture : FakeGatewayFixture
{
    protected override IPaymentGateway Wrap(ILogger logger) => new CardOnlyGateway(Fake);
}

/// <summary>Declares cards only, but implements Pix too.</summary>
public sealed class ExtraInterfaceFixture : FakeGatewayFixture
{
    protected override IReadOnlySet<GatewayMethodInterfaces> Interfaces =>
        new HashSet<GatewayMethodInterfaces> { GatewayMethodInterfaces.Card };
}

/// <summary>Puts a setting outside the kit prefix.</summary>
public sealed class SettingOutsidePrefixFixture : FakeGatewayFixture
{
    public override IReadOnlyDictionary<string, string> Settings(string prefix) =>
        new Dictionary<string, string>(base.Settings(prefix)) { ["FAKE_REGION"] = "sa-east-1" };
}

/// <summary>Reads a setting outside the kit prefix, which it does not list.</summary>
public sealed class ReadsOutsidePrefixFixture : FakeGatewayFixture
{
    public override void Register(IServiceCollection services, Func<string, string?> read, string prefix)
    {
        read("FAKE_REGION");
        base.Register(services, read, prefix);
    }
}

/// <summary>Falls back to a default when its secret key is missing.</summary>
public sealed class DefaultsMissingSettingFixture : FakeGatewayFixture
{
    public override void Register(IServiceCollection services, Func<string, string?> read, string prefix)
    {
        new PrefixedSettings(read, prefix).Required("FAKE_ACCOUNT");
        RegisterFactory(services);
        services.AddSingleton<IPaymentGateway>(Fake);
    }
}

/// <summary>Shows its secret key in the failure for a missing account.</summary>
public sealed class LeaksSettingValueFixture : FakeGatewayFixture
{
    public override void Register(IServiceCollection services, Func<string, string?> read, string prefix)
    {
        if (read($"{prefix}_FAKE_ACCOUNT") is null)
        {
            throw new InvalidOperationException(
                $"{prefix}_FAKE_ACCOUNT is missing; the key is {read($"{prefix}_FAKE_SECRET_KEY")}.");
        }

        base.Register(services, read, prefix);
    }
}

/// <summary>Checks the credentials at the company while registering.</summary>
public sealed class CallsStubWhileRegisteringFixture : FakeGatewayFixture
{
    public override void Register(IServiceCollection services, Func<string, string?> read, string prefix)
    {
        Fake.CheckCredentialsAsync(CancellationToken.None).GetAwaiter().GetResult();
        base.Register(services, read, prefix);
    }
}

/// <summary>Registers no factory.</summary>
public sealed class NoFactoryFixture : FakeGatewayFixture
{
    protected override void RegisterFactory(IServiceCollection services)
    {
    }
}

/// <summary>Its factory names another company.</summary>
public sealed class OtherCompanyFactoryFixture : FakeGatewayFixture
{
    protected override IPaymentGatewayFactory MakeFactory() => new FakePaymentGatewayFactory("other");
}

/// <summary>Its factory refuses even the fixture's credentials.</summary>
public sealed class RefusingFactoryFixture : FakeGatewayFixture
{
    protected override void RegisterFactory(IServiceCollection services) =>
        services.AddSingleton<IPaymentGatewayFactory>(new LooseFactory(Factory, _ =>
            GatewayResult<IPaymentGateway>.Declined(GatewayErrorCodes.CredentialsInvalid, "account")));
}

/// <summary>Its factory creates a gateway that does not reach the stub.</summary>
public sealed class DetachedFactoryFixture : FakeGatewayFixture
{
    protected override void RegisterFactory(IServiceCollection services) =>
        services.AddSingleton<IPaymentGatewayFactory>(new LooseFactory(Factory, _ =>
            GatewayResult<IPaymentGateway>.Succeeded(new FakePaymentGateway())));
}

/// <summary>Its factory creates a gateway from any credentials.</summary>
public sealed class LenientFactoryFixture : FakeGatewayFixture
{
    protected override void RegisterFactory(IServiceCollection services) =>
        services.AddSingleton<IPaymentGatewayFactory>(new LooseFactory(Factory, _ =>
            GatewayResult<IPaymentGateway>.Succeeded(Fake)));
}

/// <summary>Its factory refuses a missing field without naming it.</summary>
public sealed class NamelessFactoryFixture : FakeGatewayFixture
{
    protected override void RegisterFactory(IServiceCollection services) =>
        services.AddSingleton<IPaymentGatewayFactory>(new LooseFactory(Factory, credentials =>
            credentials.ContainsKey("account")
                ? GatewayResult<IPaymentGateway>.Succeeded(Fake)
                : GatewayResult<IPaymentGateway>.Declined(GatewayErrorCodes.CredentialsInvalid, "A field is missing.")));
}

/// <summary>Its factory, with two fields, shows the other field's value when one is missing.</summary>
public sealed class LeakyFactoryFixture : FakeGatewayFixture
{
    public override IReadOnlyDictionary<string, string> Credentials { get; } = new Dictionary<string, string>
    {
        ["account"] = $"acct_{Guid.NewGuid():N}",
        ["secret_key"] = $"sk_{Guid.NewGuid():N}"
    };

    protected override void RegisterFactory(IServiceCollection services) =>
        services.AddSingleton<IPaymentGatewayFactory>(new LooseFactory(Factory, credentials =>
            credentials.ContainsKey("account") && credentials.ContainsKey("secret_key") &&
            credentials.Values.All(value => value.Length > 0)
                ? GatewayResult<IPaymentGateway>.Succeeded(Fake)
                : GatewayResult<IPaymentGateway>.Declined(GatewayErrorCodes.CredentialsInvalid,
                    $"account or secret_key is missing: {string.Join(", ", credentials.Values)}"),
            [new("account", "Account", false), new("secret_key", "Secret key", true)]));
}

/// <summary>Its factory throws for missing credentials.</summary>
public sealed class ThrowingFactoryFixture : FakeGatewayFixture
{
    protected override void RegisterFactory(IServiceCollection services) =>
        services.AddSingleton<IPaymentGatewayFactory>(new LooseFactory(Factory, credentials =>
            credentials.TryGetValue("account", out var account) && account.Length > 0
                ? GatewayResult<IPaymentGateway>.Succeeded(Fake)
                : throw new KeyNotFoundException("account")));
}

/// <summary>A factory whose answers a test decides.</summary>
public sealed class LooseFactory(
    IPaymentGatewayFactory factory,
    Func<IReadOnlyDictionary<string, string>, GatewayResult<IPaymentGateway>> create,
    IReadOnlyList<GatewayCredentialField>? fields = null) : IPaymentGatewayFactory
{
    public string Company => factory.Company;

    public IReadOnlyList<GatewayCredentialField> CredentialFields => fields ?? factory.CredentialFields;

    public GatewayResult<IPaymentGateway> Create(IReadOnlyDictionary<string, string> credentials) =>
        create(credentials);
}
