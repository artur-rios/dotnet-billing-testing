using Xunit;

namespace ArturRios.Billing.Testing;

/// <summary>
/// The reference proof suite for a provider package: a checkout carries its reference together with a proof the
/// library verifies under the provider's webhook secret; an event reports a reference only when the proof beside it
/// verifies, and none for a missing, malformed or wrong proof; and a provider registered with other
/// <see cref="ReferenceProofOptions"/> than the library's defaults signs and verifies with that label, under those
/// field names (core BR-05 to BR-07).
/// </summary>
/// <typeparam name="TFixture">The provider's fixture, created afresh for every check.</typeparam>
/// <remarks>
/// <para>
/// Derive it once per fixture in the provider's test project; xUnit runs every check. The proofs are the library's
/// own: the kit makes them with <see cref="ReferenceProof.Sign"/> and checks them with
/// <see cref="ReferenceProof.Verifies"/>, under the fixture's <see cref="IBillingProviderFixture.WebhookSecret"/>,
/// and computes nothing itself.
/// </para>
/// <para>
/// A checkout is a subscription checkout for the catalog plan, monthly, and a one-off purchase checkout for the
/// catalog product, each for one unit, in every style the declaration lists, with a reference and an idempotency key
/// made for the call. The stub answers <see cref="ProviderOperations.CreateCheckout"/> with
/// <see cref="StubAnswer.Ok"/> and records, on that call, the reference and the proof the request carries, in
/// <see cref="StubCall.Reference"/> and <see cref="StubCall.Proof"/>, exactly as it received them: it verifies
/// nothing. What the provider answers is the result suite's to check, not this one's.
/// </para>
/// <para>
/// An event is a subscription event, about a subscription to the catalog plan in a declared status whose state is
/// Active (or, when the declaration lists none, as the webhook suite chooses one), and a purchase event, about one
/// unit of the catalog product: the stub builds each body from a <see cref="StubSubscriptionEvent"/> or a
/// <see cref="StubPurchaseEvent"/> whose <c>Reference</c> and <c>Proof</c> the kit sets, and writes both exactly as
/// given, a proof that does not verify and an empty one included, and neither field when the value is null. The kit
/// signs the body with the fixture's signer and reads it at the check's clock. The event must read as one about its
/// subscription, or its purchase, for a check to say anything of its reference: one that reads otherwise fails the
/// check.
/// </para>
/// <para>
/// The stub goes by the field names of the options the fixture was registered with, which the fixture tells it in
/// <see cref="IBillingProviderFixture.Register"/>: it reads a checkout's reference and proof under them, and writes
/// an event's under them. Two checks register the provider with options of the kit's own: the label
/// <c>artur-rios/billing-testing/reference-proof/v1</c>, the reference field <c>kit_ref</c> and the proof field
/// <c>kit_ref_proof</c>. A stub that keeps to the default field names there makes both fail, whatever its provider
/// does.
/// </para>
/// <para>
/// A failure never quotes a reference or a proof. A check fails under core BR-01, naming the operation, when a call
/// or a reading throws, whatever else the check asserts, and naming the catalog code when the provider says its
/// settings do not map the catalog plan or the catalog product.
/// </para>
/// </remarks>
public abstract class ReferenceProofConformance<TFixture> : ConformanceSuite<TFixture>
    where TFixture : IBillingProviderFixture, new()
{
    private const string ReadWebhook = nameof(IBillingProvider.ReadWebhook);

    private const string ValidProof = "a reference and its valid proof";

    // The options the kit registers a provider with to see it go by them: nothing in them is the library's default.
    private static readonly ReferenceProofOptions OtherOptions = new()
    {
        Label = "artur-rios/billing-testing/reference-proof/v1",
        ReferenceField = "kit_ref",
        ProofField = "kit_ref_proof"
    };

    private static readonly string OtherFields = $"('{OtherOptions.ReferenceField}' and '{OtherOptions.ProofField}')";

    // Proofs that are not what the library's Sign writes, each made from the valid one: none verifies. (A proof is 64
    // hexadecimal characters of a hash, so one with no letter to put in upper case is not met.)
    private static readonly (string Description, Func<string, string> From)[] MalformedProofs =
    [
        ("an empty proof", _ => ""),
        ("its valid proof cut one character short", valid => valid[..^1]),
        ("its valid proof with one character more", valid => $"{valid}0"),
        ("a proof of the right length that is not hexadecimal", valid => new string('z', valid.Length)),
        ("its valid proof in upper case", valid => valid.ToUpperInvariant())
    ];

    /// <summary>
    /// FR-RF-01: a checkout, a subscription one and a one-off purchase one in every declared style, reaches the stub
    /// with its reference, unchanged, and a proof <see cref="ReferenceProof.Verifies"/> accepts for that reference
    /// under the fixture's webhook secret (core BR-05).
    /// </summary>
    [Fact]
    public Task ACheckoutSendsItsReferenceWithAProofThatVerifies() => CheckAsync(check =>
        CheckoutsAreProvenAsync(check, ProviderRules.CheckoutProof, ""));

    /// <summary>
    /// FR-RF-02: a signed event carrying a reference and its valid proof, about a subscription and about a one-off
    /// purchase, reports that reference (core BR-06).
    /// </summary>
    [Fact]
    public Task AnEventWithAValidProofReportsItsReference() => CheckAsync(check =>
    {
        var kit = new ProviderDriver(check);
        Reads(kit, ProviderRules.ProvenReference, ValidProof, kit.Proof, reported: true);
        return Task.CompletedTask;
    });

    /// <summary>
    /// FR-RF-03: a signed event carrying a reference and no proof, about a subscription and about a one-off purchase,
    /// reports no reference (core BR-06).
    /// </summary>
    [Fact]
    public Task AnEventWithoutAProofReportsNoReference() => CheckAsync(check =>
    {
        Reads(new ProviderDriver(check), ProviderRules.ProvenReference, "a reference and no proof", _ => null,
            reported: false);
        return Task.CompletedTask;
    });

    /// <summary>
    /// FR-RF-04: a signed event carrying a reference and a malformed proof reports no reference, for each of five
    /// proofs: an empty one, the valid proof cut one character short, the valid proof with one character more, one of
    /// the right length that is not hexadecimal, and the valid proof in upper case (core BR-06).
    /// </summary>
    [Fact]
    public Task AnEventWithAMalformedProofReportsNoReference() => CheckAsync(check =>
    {
        var kit = new ProviderDriver(check);
        foreach (var (description, from) in MalformedProofs)
        {
            Reads(kit, ProviderRules.ProvenReference, $"a reference and {description}",
                reference => from(kit.Proof(reference)), reported: false);
        }

        return Task.CompletedTask;
    });

    /// <summary>
    /// FR-RF-05: a signed event carrying a reference and the valid proof of another reference reports no reference
    /// (core BR-06).
    /// </summary>
    [Fact]
    public Task AnEventWithAProofOfAnotherReferenceReportsNoReference() => CheckAsync(check =>
    {
        var kit = new ProviderDriver(check);
        Reads(kit, ProviderRules.ProvenReference, "a reference and the valid proof of another reference",
            _ => kit.Proof(kit.Next("reference")), reported: false);
        return Task.CompletedTask;
    });

    /// <summary>
    /// FR-RF-05: a signed event carrying a reference and a proof of that reference made under another secret than
    /// the fixture's webhook secret reports no reference (core BR-06).
    /// </summary>
    [Fact]
    public Task AnEventWithAProofMadeUnderAnotherSecretReportsNoReference() => CheckAsync(check =>
    {
        var kit = new ProviderDriver(check);
        Reads(kit, ProviderRules.ProvenReference,
            "a reference and a proof of it made under another secret than the fixture's webhook secret",
            reference => ReferenceProof.Sign(reference, kit.Next("secret"), check.ProofOptions), reported: false);
        return Task.CompletedTask;
    });

    /// <summary>
    /// FR-RF-06: registered with the kit's own reference proof options, the provider sends a checkout's reference in
    /// the reference field those options name and, in their proof field, a proof
    /// <see cref="ReferenceProof.Verifies"/> accepts under the fixture's webhook secret and their label (core BR-07).
    /// </summary>
    [Fact]
    public Task AProviderRegisteredWithOtherProofOptionsSignsWithThem() => CheckAsync(check =>
        CheckoutsAreProvenAsync(check, ProviderRules.ProofOptions,
            $" and the label of the reference proof options the provider was registered with, each in the field those options name {OtherFields}"),
        OtherOptions);

    /// <summary>
    /// FR-RF-06: registered with the kit's own reference proof options, the provider reports the reference of a
    /// signed event that carries it and its proof in the fields those options name, the proof made under their
    /// label; and reports none when the proof was made under the library's default label (core BR-07).
    /// </summary>
    [Fact]
    public Task AProviderRegisteredWithOtherProofOptionsVerifiesWithThem() => CheckAsync(check =>
    {
        var kit = new ProviderDriver(check);
        Reads(kit, ProviderRules.ProofOptions,
            $"{ValidProof}, in the fields and under the label of the reference proof options the provider was registered with {OtherFields}",
            kit.Proof, reported: true);
        Reads(kit, ProviderRules.ProofOptions,
            "a reference and a proof of it made under the library's default label, not the label the provider was registered with",
            reference => ReferenceProof.Sign(reference, check.Fixture.WebhookSecret), reported: false);
        return Task.CompletedTask;
    }, OtherOptions);

    // Opens the kit's checkouts and holds each to its reference and a proof of it, as the stub recorded them: the
    // proof is verified with the options the provider was registered with.
    private static async Task CheckoutsAreProvenAsync(CheckContext check, string rule, string asRegistered)
    {
        var kit = new ProviderDriver(check);
        foreach (var style in check.Capabilities.Styles.Order())
        {
            foreach (var (kind, request) in new[]
                     {
                         ("subscription", kit.Subscription(style)), ("purchase", kit.Purchase(style))
                     })
            {
                var what = $"a {kind} checkout in the {style} style";
                check.Stub.Answer(ProviderOperations.CreateCheckout, StubAnswer.Ok());
                var mark = check.Stub.Calls.Count;
                var answer = await kit.OpenAsync(request, $"for {what} when the stub answers Ok");
                var seen = kit.Since(mark)
                    .Where(received => received.Operation == ProviderOperations.CreateCheckout)
                    .ToList();
                var carrying = seen.Where(received => received.Reference == request.Reference).ToList();
                if (!carrying.Any(received => ReferenceProof.Verifies(received.Reference, received.Proof,
                        check.Fixture.WebhookSecret, check.ProofOptions)))
                {
                    Fail(rule,
                        $"{ProviderOperations.CreateCheckout} to send the reference of {what} with a proof that {nameof(ReferenceProof)} verifies under the fixture's webhook secret{asRegistered}",
                        seen.Count == 0
                            ? $"the stub received no {ProviderOperations.CreateCheckout} call, the provider having answered {answer}"
                            : carrying.Count == 0
                                ? seen.Any(received => received.Reference is not null)
                                    ? "the stub saw another reference"
                                    : "the stub saw no reference"
                                : carrying.Any(received => received.Proof is not null)
                                    ? "the stub saw the reference with a proof that does not verify"
                                    : "the stub saw the reference with no proof");
                }
            }
        }
    }

    // Sends a subscription event, then a purchase event, each carrying a reference made for it and the proof the check
    // gives for that reference, and holds what the provider read to the reference it must report, or to none.
    private static void Reads(ProviderDriver kit, string rule, string carrying, Func<string, string?> proof,
        bool reported)
    {
        foreach (var purchase in new[] { false, true })
        {
            var about = purchase ? "purchase" : "subscription";
            var reference = kit.Next("reference");
            var source = $"a {about} event carrying {carrying}";
            var read = purchase
                ? kit.ReadSigned(kit.PurchaseEvent() with { Reference = reference, Proof = proof(reference) },
                    $"for {source}")
                : kit.ReadSigned(
                    kit.SubscriptionEvent(kit.TypicalStatus()) with { Reference = reference, Proof = proof(reference) },
                    $"for {source}");
            var (found, carried) = (purchase, read) switch
            {
                (true, WebhookReading.Event { BillingEvent.Purchase: { } bought }) => (true, bought.Reference),
                (false, WebhookReading.Event { BillingEvent.Subscription: { } subscription }) =>
                    (true, subscription.Reference),
                _ => (false, null)
            };
            if (!found)
            {
                Fail(rule, $"{ReadWebhook} to read the {about} of {source}",
                    $"it read {ProviderDriver.Described(read)}");
            }

            if (reported && carried != reference)
            {
                Fail(rule, $"{ReadWebhook} to report the reference of {source}",
                    carried is null ? "it reported no reference" : "it reported another reference");
            }

            if (!reported && carried is not null)
            {
                Fail(rule, $"{ReadWebhook} to report no reference for {source}",
                    carried == reference ? "it reported the reference" : "it reported another reference");
            }
        }
    }
}
