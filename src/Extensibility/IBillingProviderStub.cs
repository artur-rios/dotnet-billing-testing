namespace ArturRios.Billing.Testing;

/// <summary>
/// A provider's stubbed API, behind the kit's interface. The provider keeps its own stub, which knows its API's wire
/// format; the kit programs it only with neutral <see cref="StubAnswer"/>s and reads back the calls it received.
/// </summary>
/// <remarks>
/// A stub may be built on <see cref="ProgrammableHttpHandler"/>. Every request the provider under test makes must reach
/// it: a request that goes around it fails the check (the kit's stubs-only rule).
/// </remarks>
public interface IBillingProviderStub
{
    /// <summary>
    /// The calls the stub received, in the order they arrived, each with what the provider's API would have seen.
    /// </summary>
    IReadOnlyList<StubCall> Calls { get; }

    /// <summary>
    /// Queues an answer for the next call of an operation. Answers queued for the same operation are given in the order
    /// they were queued.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The answer serves the operation's next call whatever checkout, subscription or customer id that call names: the
    /// kit makes its ids for each check and never tells the stub. A stub built on <see cref="ProgrammableHttpHandler"/>,
    /// which matches a path exactly, therefore routes its provider's requests to operations itself where a path
    /// carries an id.
    /// </para>
    /// <para>
    /// An <see cref="StubAnswerKinds.Ok"/> answer queued for <see cref="ProviderOperations.CreateCheckout"/> opens the
    /// checkout the request asks for, a subscription to the catalog plan or a one-off purchase of the catalog product,
    /// in the style it asks for. The stub records on that call the reference and the proof the request carries, in
    /// <see cref="StubCall.Reference"/> and <see cref="StubCall.Proof"/>, read under the field names of the
    /// <see cref="ReferenceProofOptions"/> its fixture was registered with, and verifies neither.
    /// </para>
    /// <para>
    /// A <see cref="StubAnswerKinds.Status"/> answer queued for <see cref="ProviderOperations.GetCheckoutState"/> or
    /// <see cref="ProviderOperations.CancelCheckout"/> says what the checkout that call names is: it has the answer's
    /// status and, when the answer carries one, its expiry. Queued for a cancel, it answers every request the package
    /// makes to cancel that checkout, the read of it included where the package reads before it cancels, and lets an
    /// open checkout be canceled where the provider can cancel one.
    /// </para>
    /// <para>
    /// A <see cref="StubAnswerKinds.Status"/> answer queued for <see cref="ProviderOperations.GetSubscriptionState"/>
    /// says what the subscription that call names is: it has the answer's status, which the stub reports exactly as
    /// given, documented by its provider or not. An <see cref="StubAnswerKinds.Ok"/> answer queued for
    /// <see cref="ProviderOperations.CancelSubscription"/> accepts the cancellation, at once or at the end of the
    /// period, and the stub records which one the request asked for in <see cref="StubCall.CancellationTiming"/>.
    /// </para>
    /// <para>
    /// An <see cref="StubAnswerKinds.Ok"/> answer queued for <see cref="ProviderOperations.CreatePortalSession"/>
    /// accepts the session and gives the portal's address. One queued for <see cref="ProviderOperations.GetPrices"/>
    /// answers every request the package makes to read its prices, and lists a price for each cycle of the
    /// conformance catalog's plan and for its product, under the provider ids the fixture's settings map them to,
    /// each with an amount in every currency the fixture's capability declaration lists.
    /// </para>
    /// </remarks>
    /// <param name="operation">The operation whose next call gets the answer.</param>
    /// <param name="answer">What the stub does on that call.</param>
    void Answer(ProviderOperations operation, StubAnswer answer);

    /// <summary>Builds the body the provider sends for an event about a subscription, unsigned.</summary>
    /// <remarks>
    /// The kit signs the body with the fixture's <see cref="IWebhookSigner"/> and hands it to the provider under
    /// test's <see cref="IBillingProvider.ReadWebhook"/>: building it is not a call, and records none.
    /// </remarks>
    /// <param name="subscriptionEvent">
    /// The event, in neutral terms, with the reference and the proof it carries back from its checkout, when the kit
    /// sets them.
    /// </param>
    /// <returns>The raw body, as the provider sends it.</returns>
    string SubscriptionEventBody(StubSubscriptionEvent subscriptionEvent);

    /// <summary>Builds the body the provider sends for an event about a one-off purchase, unsigned.</summary>
    /// <remarks>
    /// The kit signs the body with the fixture's <see cref="IWebhookSigner"/> and hands it to the provider under
    /// test's <see cref="IBillingProvider.ReadWebhook"/>, which must read it as an event: building it is not a call,
    /// and records none.
    /// </remarks>
    /// <param name="purchaseEvent">
    /// The event, in neutral terms, with the reference and the proof it carries back from its checkout, when the kit
    /// sets them.
    /// </param>
    /// <returns>The raw body, as the provider sends it.</returns>
    string PurchaseEventBody(StubPurchaseEvent purchaseEvent);

    /// <summary>
    /// Builds a body the provider would never send, unsigned: one its package cannot read as an event, because it is
    /// not in the provider's wire format or lacks what every event of the provider carries.
    /// </summary>
    /// <remarks>
    /// The kit signs the body with the fixture's <see cref="IWebhookSigner"/>, which must therefore sign a body that
    /// is no event, and hands it to the provider under test's <see cref="IBillingProvider.ReadWebhook"/>, which must
    /// read it Unreadable: authentic, and not an event the contract knows. Building it is not a call, and records
    /// none.
    /// </remarks>
    /// <returns>The raw body.</returns>
    string MalformedEventBody();
}
