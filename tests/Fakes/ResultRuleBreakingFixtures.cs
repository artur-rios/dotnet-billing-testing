namespace ArturRios.Billing.Testing.Tests.Fakes;

/// <summary>Its provider throws when its API answers a server error (UC-02 AF-01).</summary>
public sealed class ThrowsOnServerErrorFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ThrowsOnServerError;
}

/// <summary>Its provider throws when its API's answer is not what was asked (UC-02 AF-01).</summary>
public sealed class ThrowsOnUnexpectedAnswerFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ThrowsOnUnexpectedAnswer;
}

/// <summary>Its provider throws when opening the portal times out, and only then (UC-02 AF-01).</summary>
public sealed class PortalThrowsOnTimeoutFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.PortalThrowsOnTimeout;
}

/// <summary>Its provider answers Ok with no value (FR-RS-01).</summary>
public sealed class OkWithoutValueFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.OkWithoutValue;
}

/// <summary>Its provider answers Unavailable when its API answers Ok (FR-RS-01).</summary>
public sealed class OkAsUnavailableFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.OkAsUnavailable;
}

/// <summary>Its provider answers Ok with false to a change its API made (FR-RS-01).</summary>
public sealed class AnswersFalseToChangesFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.AnswersFalseToChanges;
}

/// <summary>Its provider answers the read of a subscription Ok with a state the contract does not define (FR-RS-01).</summary>
public sealed class AnswersAnUndefinedSubscriptionStateFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.AnswersAnUndefinedSubscriptionState;
}

/// <summary>Its provider answers a client error Rejected with no code (UC-02 AF-02).</summary>
public sealed class RejectsWithoutCodeFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.RejectsWithoutCode;
}

/// <summary>Its provider answers a client error Rejected with a code of its own (UC-02 AF-02).</summary>
public sealed class RejectsWithAnotherCodeFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.RejectsWithAnotherCode;
}

/// <summary>Its provider answers a client error Unavailable (FR-RS-02).</summary>
public sealed class ClientErrorAsUnavailableFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ClientErrorAsUnavailable;
}

/// <summary>Its provider answers a server error Rejected (UC-02 AF-03).</summary>
public sealed class ServerErrorAsRejectedFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ServerErrorAsRejected;
}

/// <summary>Its provider answers a timeout Rejected (UC-02 AF-03).</summary>
public sealed class TimeoutAsRejectedFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.TimeoutAsRejected;
}

/// <summary>Its provider answers a network failure Rejected (UC-02 AF-03).</summary>
public sealed class NetworkFailureAsRejectedFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.NetworkFailureAsRejected;
}

/// <summary>Its provider answers Ok to an answer that is not what was asked (UC-02 AF-03).</summary>
public sealed class UnexpectedAnswerAsOkFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.UnexpectedAnswerAsOk;
}

/// <summary>Its provider answers a client error on the read of a subscription Rejected with its code (UC-02 AF-05).</summary>
public sealed class RejectsUnreadableSubscriptionFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.RejectsUnreadableSubscription;
}

/// <summary>Its provider answers a client error on the read of a subscription Ok, not canceled (UC-02 AF-05).</summary>
public sealed class ReadsRefusedSubscriptionAsOkFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ReadsRefusedSubscriptionAsOk;
}

/// <summary>Its provider checks no idempotency key (UC-02 AF-04).</summary>
public sealed class SkipsKeyValidationFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.SkipsKeyValidation;
}

/// <summary>Its provider takes a key of 256 characters (UC-02 AF-04).</summary>
public sealed class AcceptsA256CharacterKeyFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.AcceptsA256CharacterKey;
}

/// <summary>Its provider calls its API before refusing a key (UC-02 AF-04).</summary>
public sealed class CallsBeforeValidatingKeysFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.CallsBeforeValidatingKeys;
}

/// <summary>Its provider sends its API another key than the one it was given (UC-02 AF-04).</summary>
public sealed class RewritesIdempotencyKeysFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.RewritesKeys;
}

/// <summary>Declared to take keys, its provider sends its API none (UC-02 AF-04).</summary>
public sealed class SendsNoKeysFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.SendsNoKeys;
}

/// <summary>Its provider answers a quantity change without calling its API (UC-02 AF-04).</summary>
public sealed class AnswersQuantityChangesLocallyFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.AnswersQuantityChangesLocally;
}

/// <summary>Declared able to cancel a checkout, its provider only reads it and sends no key (UC-02 AF-04).</summary>
public sealed class UndeclaredCannotCancelFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.CannotCancelCheckout;
}

/// <summary>
/// A provider whose API takes no idempotency key, which says so: it sends none, and still refuses a missing or
/// over-long key before any call.
/// </summary>
public sealed class TakesNoKeysFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => base.Capabilities with { TakesIdempotencyKeys = false };

    protected override ProviderBreaks Breaks => ProviderBreaks.SendsNoKeys;
}

/// <summary>Declared to take no key, its provider checks none either (UC-02 AF-04).</summary>
public sealed class TakesNoKeysAndChecksNoneFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => base.Capabilities with { TakesIdempotencyKeys = false };

    protected override ProviderBreaks Breaks => ProviderBreaks.SkipsKeyValidation;
}

/// <summary>
/// A provider that cannot cancel a checkout, which says so: canceling reads the checkout, sending no key, and answers
/// NotCancelable with its expiry.
/// </summary>
public sealed class CannotCancelCheckoutFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => base.Capabilities with { CanCancelCheckout = false };

    protected override ProviderBreaks Breaks => ProviderBreaks.CannotCancelCheckout;
}
