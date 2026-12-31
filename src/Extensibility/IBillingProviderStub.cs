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
    /// A <see cref="StubAnswerKinds.Status"/> answer queued for <see cref="ProviderOperations.GetCheckoutState"/> or
    /// <see cref="ProviderOperations.CancelCheckout"/> says what the checkout that call names is: it has the answer's
    /// status and, when the answer carries one, its expiry. Queued for a cancel, it answers every request the package
    /// makes to cancel that checkout, the read of it included where the package reads before it cancels, and lets an
    /// open checkout be canceled where the provider can cancel one.
    /// </para>
    /// </remarks>
    /// <param name="operation">The operation whose next call gets the answer.</param>
    /// <param name="answer">What the stub does on that call.</param>
    void Answer(ProviderOperations operation, StubAnswer answer);
}
