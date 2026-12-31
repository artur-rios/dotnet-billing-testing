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
    CannotCancelCheckout,

    /// <summary>Opens a hosted checkout with a client secret and no address (core BR-19).</summary>
    OpensHostedCheckoutsWithoutAUrl,

    /// <summary>
    /// Opens an embedded checkout with an address and no client secret, as a provider whose page the app opens does:
    /// never a break.
    /// </summary>
    EmbedsWithAUrl,

    /// <summary>Calls its API before refusing a request the library refuses (core BR-29).</summary>
    CallsBeforeRefusingRequests,

    /// <summary>Refuses what the library refuses with a code of its own (core BR-29).</summary>
    RefusesWithItsOwnCodes,

    /// <summary>Opens a checkout whose coupon code is not in its coupon map, without the coupon (core BR-18).</summary>
    IgnoresUnknownCoupons,

    /// <summary>Takes a reference of 201 characters, one more than the contract allows (core BR-04).</summary>
    AcceptsA201CharacterReference,

    /// <summary>Takes a quantity of zero, one less than the contract allows (core BR-17).</summary>
    AcceptsAQuantityOfZero,

    /// <summary>Opens a checkout for a plan or product code that is not in its plan map (core BR-20).</summary>
    SellsUnmappedCodes,

    /// <summary>Refuses a product code that is not in its plan map as an unknown plan (core BR-20).</summary>
    ReportsAnUnknownProductAsAnUnknownPlan,

    /// <summary>Checks no customer email (core BR-48).</summary>
    SkipsEmailValidation,

    /// <summary>Refuses every customer email as malformed (core BR-48).</summary>
    RefusesEveryEmail,

    /// <summary>Sends its API no customer email (core BR-48).</summary>
    DropsTheCustomerEmail,

    /// <summary>Sends its API another email than the customer's (core BR-48).</summary>
    SendsAnotherEmail,

    /// <summary>Reads every checkout its API documents as Open (core BR-15).</summary>
    ReadsEveryCheckoutAsOpen,

    /// <summary>Reports a checkout's status in upper case, not as its API wrote it (core BR-15).</summary>
    NormalizesRawStatuses,

    /// <summary>Reads a checkout status its API does not document as Open (core BR-15).</summary>
    GuessesUndocumentedStatuses,

    /// <summary>Answers a checkout status its API does not document Rejected (core BR-15).</summary>
    RejectsUndocumentedStatuses,

    /// <summary>Throws on a checkout status its API does not document (core BR-01).</summary>
    ThrowsOnUndocumentedStatuses,

    /// <summary>Cancels a checkout that had already expired, and answers Canceled (core BR-14).</summary>
    CancelsExpiredCheckouts,

    /// <summary>Cancels a checkout that had already been paid, and answers Canceled (core BR-14).</summary>
    CancelsPaidCheckouts,

    /// <summary>
    /// Cancels no checkout, and answers NotCancelable with an expiry of its own, not the one its API gave (core BR-14).
    /// </summary>
    CannotCancelAndInventsTheExpiry,

    /// <summary>
    /// Cancels no checkout, and answers NotCancelable without looking at the checkout's status, expired and paid ones
    /// included (core BR-14).
    /// </summary>
    CannotCancelWhateverTheStatus
}
