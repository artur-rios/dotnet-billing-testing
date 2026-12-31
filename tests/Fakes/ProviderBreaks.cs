namespace ArturRios.Billing.Testing.Tests.Fakes;

/// <summary>The one thing a <see cref="FakeBillingProvider"/> does otherwise than the conforming one.</summary>
public enum ProviderBreaks
{
    /// <summary>Keeps the contract.</summary>
    Nothing,

    /// <summary>Throws when its API answers a server error (core BR-01).</summary>
    ThrowsOnServerError,

    /// <summary>Throws when its API's answer is not what was asked (core BR-01).</summary>
    ThrowsOnUnexpectedAnswer,

    /// <summary>Throws when opening the portal times out, and keeps the contract everywhere else (core BR-01).</summary>
    PortalThrowsOnTimeout,

    /// <summary>Answers Ok with no value (core BR-01).</summary>
    OkWithoutValue,

    /// <summary>Answers Unavailable when its API answers Ok (core BR-01).</summary>
    OkAsUnavailable,

    /// <summary>Answers Ok with false to a change its API made (core BR-01).</summary>
    AnswersFalseToChanges,

    /// <summary>Answers the read of a subscription Ok with a state the contract does not define (core BR-01).</summary>
    AnswersAnUndefinedSubscriptionState,

    /// <summary>Answers a client error Rejected with no code (core BR-02).</summary>
    RejectsWithoutCode,

    /// <summary>Answers a client error Rejected with a code of its own (core BR-02).</summary>
    RejectsWithAnotherCode,

    /// <summary>Answers a client error Unavailable (core BR-02).</summary>
    ClientErrorAsUnavailable,

    /// <summary>Answers a server error Rejected (core BR-03).</summary>
    ServerErrorAsRejected,

    /// <summary>Answers a timeout Rejected (core BR-03).</summary>
    TimeoutAsRejected,

    /// <summary>Answers a network failure Rejected (core BR-03).</summary>
    NetworkFailureAsRejected,

    /// <summary>Answers Ok to an answer that is not what was asked (core BR-03).</summary>
    UnexpectedAnswerAsOk,

    /// <summary>Answers a client error on the read of a subscription Rejected with its code (core BR-13).</summary>
    RejectsUnreadableSubscription,

    /// <summary>Answers a client error on the read of a subscription Ok, not canceled (core BR-13).</summary>
    ReadsRefusedSubscriptionAsOk,

    /// <summary>Checks no idempotency key (core BR-47).</summary>
    SkipsKeyValidation,

    /// <summary>Takes a key of 256 characters, one more than the contract allows (core BR-47).</summary>
    AcceptsA256CharacterKey,

    /// <summary>Calls its API before refusing a key (core BR-47).</summary>
    CallsBeforeValidatingKeys,

    /// <summary>Sends its API another key than the one it was given (core BR-47).</summary>
    RewritesKeys,

    /// <summary>Sends its API no key: a break only for a provider declared to take keys (core BR-47).</summary>
    SendsNoKeys,

    /// <summary>Answers a quantity change Ok without calling its API (core BR-47).</summary>
    AnswersQuantityChangesLocally,

    /// <summary>
    /// Cancels no checkout: it reads the checkout, sending no key, and answers NotCancelable with its expiry. A break
    /// only for a provider declared able to cancel.
    /// </summary>
    CannotCancelCheckout
}
