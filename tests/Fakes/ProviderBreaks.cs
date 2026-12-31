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

    /// <summary>
    /// Refuses what the library refuses, in a checkout, a plan change or a quantity change, with a code of its own
    /// (core BR-29).
    /// </summary>
    RefusesWithItsOwnCodes,

    /// <summary>Opens a checkout whose coupon code is not in its coupon map, without the coupon (core BR-18).</summary>
    IgnoresUnknownCoupons,

    /// <summary>Takes a reference of 201 characters, one more than the contract allows (core BR-04).</summary>
    AcceptsA201CharacterReference,

    /// <summary>
    /// Takes a quantity of zero, one less than the contract allows, in a checkout and in a quantity change (core BR-17).
    /// </summary>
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

    /// <summary>
    /// Reports a status in upper case, not as its API wrote it: a checkout's (core BR-15) and, in an event, a
    /// subscription's (core BR-12).
    /// </summary>
    NormalizesRawStatuses,

    /// <summary>Reads a checkout status its API does not document as Open (core BR-15).</summary>
    GuessesUndocumentedStatuses,

    /// <summary>Answers a checkout status its API does not document Rejected (core BR-15).</summary>
    RejectsUndocumentedStatuses,

    /// <summary>
    /// Throws on a status its API does not document: a checkout's, and a subscription's, read or in an event (core
    /// BR-01).
    /// </summary>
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
    CannotCancelWhateverTheStatus,

    /// <summary>Reads every subscription its API documents as Active (core BR-11).</summary>
    ReadsEverySubscriptionAsActive,

    /// <summary>
    /// Takes a subscription status its API does not document as active: Active in an event, and NotCanceled when asked
    /// whether the subscription is canceled (core BR-11 and BR-13).
    /// </summary>
    TakesUndocumentedSubscriptionStatusesAsActive,

    /// <summary>Answers NotCanceled to the read of a subscription its API says is canceled (core BR-13).</summary>
    NeverAnswersCanceled,

    /// <summary>Answers Canceled to the read of a subscription its API says is past due (core BR-13).</summary>
    ReadsAPastDueSubscriptionAsCanceled,

    /// <summary>Reports the catalog plan for a provider id that is not in its plan map (core BR-21).</summary>
    GuessesThePlanOfAnUnmappedId,

    /// <summary>Reports no subscription as set to cancel, whatever its API says (core BR-12).</summary>
    IgnoresScheduledCancellations,

    /// <summary>Reports a scheduled cancellation a day after the time its API gave (core BR-12).</summary>
    ReportsAnotherCancellationTime,

    /// <summary>Reports a subscription as set to cancel, without the time its API gave (core BR-12).</summary>
    SetsToCancelWithoutSayingWhen,

    /// <summary>Reads an event about a subscription as an event about nothing (core BR-11).</summary>
    DropsTheSubscriptionOfAnEvent,

    /// <summary>Asks its API to move a subscription to a plan code that is not in its plan map (core BR-20).</summary>
    ChangesToUnmappedPlans,

    /// <summary>Asks its API to cancel a subscription at once, whatever timing it was asked (core BR-49).</summary>
    CancelsImmediatelyWhateverTheTiming,

    /// <summary>Asks its API to cancel a subscription without saying when (core BR-49).</summary>
    SendsNoCancellationTiming,

    /// <summary>Answers a subscription cancellation Ok without calling its API (core BR-49).</summary>
    AnswersCancellationsLocally,

    /// <summary>Throws when asked to cancel a subscription at the end of its period (core BR-01).</summary>
    ThrowsOnAPeriodEndCancellation,

    /// <summary>Answers the portal with a relative address (kit FR-PP-01).</summary>
    AnswersARelativePortalAddress,

    /// <summary>Lists no price for the yearly cycle of a plan (core BR-22).</summary>
    LeavesOutYearlyPrices,

    /// <summary>Lists no price for a one-off product (core BR-22).</summary>
    LeavesOutProductPrices,

    /// <summary>Lists every price twice (core BR-22).</summary>
    ListsEveryPriceTwice,

    /// <summary>Lists a null among its prices (core BR-42).</summary>
    ListsANullPrice,

    /// <summary>Lists a one-off product's price with a monthly cycle (core BR-22).</summary>
    PricesProductsMonthly,

    /// <summary>
    /// Reports the first amount of each price and no other: a break only for a provider declared to sell in more than
    /// one currency (core BR-42).
    /// </summary>
    ReportsOneAmountPerPrice,

    /// <summary>
    /// Reads every amount as negative and builds a <see cref="PriceAmount"/> of it, which the library refuses: the
    /// refusal escapes (core BR-01).
    /// </summary>
    ReadsAmountsAsNegative,

    /// <summary>Lists every price at zero, the least an amount can be, as what is free costs: never a break.</summary>
    PricesEverythingAtZero,

    /// <summary>
    /// Answers prices with an amount of minus one, forged around the library's constructors (core BR-22).
    /// </summary>
    ForgesNegativeAmounts,

    /// <summary>Answers prices with a currency code of two letters, forged (core BR-22).</summary>
    ForgesTwoLetterCurrencies,

    /// <summary>Answers prices with a currency code of four letters, forged (core BR-22).</summary>
    ForgesFourLetterCurrencies,

    /// <summary>Answers prices with a currency code of three characters that are not all letters, forged (core BR-22).</summary>
    ForgesCurrenciesWithADigit,

    /// <summary>Answers prices whose amounts have no currency code, forged (core BR-22).</summary>
    ForgesAmountsWithNoCurrency,

    /// <summary>Answers prices holding a null in place of an amount, forged (core BR-22).</summary>
    ForgesNullAmounts,

    /// <summary>Answers prices with no amount, forged (core BR-42).</summary>
    ForgesPricesWithNoAmount,

    /// <summary>Answers prices with no list of amounts at all, forged (core BR-42).</summary>
    ForgesPricesWithNoAmountList,

    /// <summary>Answers prices with two amounts in the same currency, forged (core BR-42).</summary>
    ForgesTwoAmountsInOneCurrency,

    /// <summary>
    /// Takes any signature written in its form, within the tolerance, without checking it against its secret (core
    /// BR-08).
    /// </summary>
    VerifiesNoSignature,

    /// <summary>Reads a webhook that carries no signature header, as if it were signed (core BR-08).</summary>
    ReadsUnsignedWebhooks,

    /// <summary>Takes a signature however long before <c>now</c> it was made (core BR-08).</summary>
    TakesOldSignatures,

    /// <summary>Takes a signature however long after <c>now</c> it was made (core BR-08).</summary>
    TakesSignaturesFromTheFuture,

    /// <summary>Refuses a signature made exactly its tolerance from <c>now</c>, either way (core BR-08).</summary>
    RefusesASignatureAtTheTolerance,

    /// <summary>Refuses every signature made after <c>now</c>, within its tolerance or not (core BR-08).</summary>
    RefusesSignaturesFromTheFuture,

    /// <summary>
    /// Checks a signature's time against a clock of its own, stopped at the kit's start time, not against the
    /// <c>now</c> it is passed (core BR-08).
    /// </summary>
    ReadsItsOwnClock,

    /// <summary>Reads an authentic event about a one-off purchase Unreadable (core BR-08).</summary>
    ReadsNoPurchaseEvent,

    /// <summary>Finds its signature header only under the exact name its API writes (core BR-09).</summary>
    MatchesHeaderNamesExactly,

    /// <summary>
    /// Finds its signature header under the name its API writes, all in lower case or all in upper case, and in no
    /// other case (core BR-09).
    /// </summary>
    MissesMixedCaseHeaderNames,

    /// <summary>
    /// Reads an event without its subscription when its signature header arrives under another case than its API
    /// writes (core BR-09).
    /// </summary>
    DropsTheSubscriptionUnderRecasedHeaders,

    /// <summary>Reads an authentic body it cannot parse Invalid (core BR-10).</summary>
    ReadsMalformedBodiesInvalid,

    /// <summary>Reads an authentic body it cannot parse as an event about nothing (core BR-10).</summary>
    ReadsMalformedBodiesAsEvents,

    /// <summary>Answers no reading at all, a null, to an empty body (core BR-10).</summary>
    AnswersNoReadingToAnEmptyBody,

    /// <summary>Throws on an authentic body it cannot parse (core BR-01).</summary>
    ThrowsOnMalformedBodies,

    /// <summary>Throws when a webhook carries no signature header (core BR-01).</summary>
    ThrowsOnAMissingSignatureHeader,

    /// <summary>Throws when its signature header holds something that is not a signature (core BR-01).</summary>
    ThrowsOnAnUnreadableSignature,

    /// <summary>Opens a checkout that carries neither its reference nor a proof (core BR-05).</summary>
    SendsNoReference,

    /// <summary>Opens a checkout that carries its reference with no proof beside it (core BR-05).</summary>
    SendsTheReferenceWithoutAProof,

    /// <summary>Opens a checkout that carries another reference than the request's, with that one's proof (core BR-05).</summary>
    SendsAnotherReference,

    /// <summary>
    /// Opens a checkout whose proof is made under another secret than the one it reads its webhooks with (core BR-05).
    /// </summary>
    ProvesReferencesUnderAnotherSecret,

    /// <summary>Proves the reference of a subscription checkout, and not of a one-off purchase checkout (core BR-05).</summary>
    ProvesNoPurchaseCheckout,

    /// <summary>
    /// Proves the reference of a hosted checkout, and not of an embedded one: a break only for a provider declared to
    /// embed (core BR-05).
    /// </summary>
    ProvesNoEmbeddedCheckout,

    /// <summary>Reports no reference, whatever proof an event carries (core BR-06).</summary>
    ReportsNoReference,

    /// <summary>Reports the reference of a subscription whose proof verifies, and of no one-off purchase (core BR-06).</summary>
    ReportsNoPurchaseReference,

    /// <summary>Reports a reference whose proof verifies in upper case, not as the event carries it (core BR-06).</summary>
    NormalizesReferences,

    /// <summary>
    /// Reports a word of its own, not null, as the reference of an event whose proof is missing or does not verify
    /// (core BR-06).
    /// </summary>
    ReportsAPlaceholderForAnUnprovenReference,

    /// <summary>Reports a reference that comes with no proof at all, and checks a proof when there is one (core BR-06).</summary>
    ReportsUnprovenReferences,

    /// <summary>Takes an empty proof as none asked, and reports the reference (core BR-06).</summary>
    TakesAnEmptyProof,

    /// <summary>Compares a proof up to its own length, so the start of the valid proof is taken (core BR-06).</summary>
    TakesAProofCutShort,

    /// <summary>Compares the start of a proof, so the valid proof with something after it is taken (core BR-06).</summary>
    IgnoresWhatFollowsAProof,

    /// <summary>Takes any proof as long as the valid one, whatever it holds (core BR-06).</summary>
    TakesAnyProofOfTheRightLength,

    /// <summary>
    /// Takes any proof written as one is, 64 lowercase hexadecimal characters, without computing the valid one (core
    /// BR-06).
    /// </summary>
    TakesAnyWellFormedProof,

    /// <summary>Compares a proof with the valid one whatever the case of its letters (core BR-06).</summary>
    ComparesProofsIgnoringCase,

    /// <summary>Decodes a proof as hexadecimal before comparing it, and throws on one that is not (core BR-01).</summary>
    ThrowsOnAProofItCannotDecode,

    /// <summary>
    /// Makes a checkout's proof with the library's default label and field names, whatever options it was registered
    /// with, and verifies an event's as it was told (core BR-07).
    /// </summary>
    SignsWithTheDefaultProofOptions,

    /// <summary>
    /// Verifies an event's proof with the library's default label and field names, whatever options it was registered
    /// with, and makes a checkout's as it was told (core BR-07).
    /// </summary>
    VerifiesWithTheDefaultProofOptions,

    /// <summary>
    /// Takes a proof made under the library's default label as well as one made under the label it was registered
    /// with (core BR-07).
    /// </summary>
    TakesProofsUnderTheDefaultLabelToo,

    /// <summary>
    /// As billing off, answers Ok with a value, where billing off answers Unavailable: every operation, or the one a
    /// <see cref="FakeBillingOffProvider"/> is told (core BR-25).
    /// </summary>
    BillingOffAnswersOk,

    /// <summary>
    /// As billing off, answers Rejected with a code of its own, where billing off answers Unavailable: every
    /// operation, or the one a <see cref="FakeBillingOffProvider"/> is told (core BR-25).
    /// </summary>
    BillingOffRejects,

    /// <summary>
    /// As billing off, throws, where billing off answers Unavailable: every operation, or the one a
    /// <see cref="FakeBillingOffProvider"/> is told (core BR-25).
    /// </summary>
    BillingOffThrows,

    /// <summary>
    /// As billing off, reads a webhook Unreadable, where billing off reads it Invalid: every webhook, or the one a
    /// <see cref="FakeBillingOffProvider"/> is told (core BR-25).
    /// </summary>
    BillingOffReadsWebhooksUnreadable,

    /// <summary>
    /// As billing off, reads a webhook as an event it never verified, where billing off reads it Invalid (core BR-25).
    /// </summary>
    BillingOffReadsWebhooksAsEvents,

    /// <summary>As billing off, throws when it is given a webhook, where billing off reads it Invalid (core BR-25).</summary>
    BillingOffThrowsOnWebhooks,

    /// <summary>As billing off, answers no reading to a webhook, where billing off reads it Invalid (core BR-25).</summary>
    BillingOffAnswersNoReading,

    /// <summary>Logs the customer id it opens a portal for, in the line's message (kit BR-16).</summary>
    LogsCustomerIds,

    /// <summary>Logs the id of every subscription it is asked about, in the line's message (kit BR-16).</summary>
    LogsSubscriptionIds,

    /// <summary>Logs the id of every checkout it is asked about, in the line's message (kit BR-16).</summary>
    LogsCheckoutIds,

    /// <summary>Logs the reference of every checkout it opens, in the line's message (kit BR-16).</summary>
    LogsReferences,

    /// <summary>Logs every idempotency key it is given, in the line's message (kit BR-16).</summary>
    LogsIdempotencyKeys,

    /// <summary>Logs the address it calls for a subscription, with the subscription's id in its path (kit BR-16).</summary>
    LogsRealUrls,

    /// <summary>
    /// Logs the customer id it opens a portal for as a structured value of the line, which its message does not show
    /// (kit BR-16).
    /// </summary>
    LogsCustomerIdsAsStructuredValues,

    /// <summary>
    /// Logs the idempotency keys of a call as a list, one structured value of the line, which its message does not
    /// show (kit BR-16).
    /// </summary>
    LogsIdempotencyKeysAsAListedValue,

    /// <summary>Logs inside a scope that holds the subscription's id as a named value (kit BR-16).</summary>
    LogsSubscriptionIdsInScopes,

    /// <summary>Logs inside a scope whose message names the checkout's id (kit BR-16).</summary>
    LogsCheckoutIdsInMessageScopes,

    /// <summary>Logs an exception whose message names the reference of the checkout it opens (kit BR-16).</summary>
    LogsReferencesInExceptions,

    /// <summary>Logs an exception whose inner exception names the idempotency key it was given (kit BR-16).</summary>
    LogsIdempotencyKeysInInnerExceptions,

    /// <summary>Logs every id, reference and idempotency key a call gives it (kit BR-16).</summary>
    LogsEveryIdReferenceAndKey,

    /// <summary>Logs the webhook secret it verifies a webhook under (kit BR-16).</summary>
    LogsItsWebhookSecret,

    /// <summary>Logs the body of every webhook it is given (kit BR-16).</summary>
    LogsWebhookBodies,

    /// <summary>Logs the body of every authentic webhook it cannot read as an event (kit BR-16).</summary>
    LogsUnreadableBodies,

    /// <summary>
    /// Logs the body of an authentic webhook it cannot read as an event only when it is shorter than the shortest one
    /// the kit looks for, such as <c>null</c> or <c>{}</c>: no break.
    /// </summary>
    LogsShortUnreadableBodies,

    /// <summary>Logs the id of the subscription an event it reads is about (kit BR-16).</summary>
    LogsTheSubscriptionsOfEvents,

    /// <summary>Logs the reference an event it reads reports (kit BR-16).</summary>
    LogsTheReferencesOfEvents,

    /// <summary>
    /// Logs the customer email of a checkout, which the kit's BR-16 does not list: the kit does not look for it.
    /// </summary>
    LogsCustomerEmails,

    /// <summary>
    /// Logs what the contract lets a provider log: the operation, its API's answer with its error code and its status,
    /// the plan and coupon codes, and an event's id, type and size. No break.
    /// </summary>
    LogsWhatIsNotForbidden
}
