using Xunit;

namespace ArturRios.Billing.Testing;

/// <summary>
/// The webhook suite for a provider package: a webhook is read only when its signature verifies, under the provider's
/// own secret, against the <c>now</c> the caller passes and within the declared tolerance, at its edges; an authentic
/// webhook whose payload is malformed is Unreadable; header names are matched in any case; and reading never throws
/// (core BR-01 and BR-08 to BR-10).
/// </summary>
/// <typeparam name="TFixture">The provider's fixture, created afresh for every check.</typeparam>
/// <remarks>
/// <para>
/// Derive it once per fixture in the provider's test project; xUnit runs every check. The tolerance is read from the
/// capability declaration, never from what the provider takes.
/// </para>
/// <para>
/// A webhook is a body the stub builds, with <see cref="IBillingProviderStub.SubscriptionEventBody"/>,
/// <see cref="IBillingProviderStub.PurchaseEventBody"/> or <see cref="IBillingProviderStub.MalformedEventBody"/>,
/// which the kit signs with the fixture's signer and hands to <see cref="IBillingProvider.ReadWebhook"/> with the
/// check's clock as <c>now</c>. The subscription event is about a subscription to the catalog plan, monthly, in a
/// declared status whose state is Active or, when the declaration lists none, the first that is not Canceled, then
/// the first it lists, then a status of the kit's own; the purchase event is about one unit of the catalog product.
/// What an event says about its subscription or its purchase is not this suite's to check: an event is enough.
/// </para>
/// <para>
/// The signer signs whatever body it is given, at whatever time: the kit also has it sign the stub's malformed body
/// and bodies of its own that are no event, an empty one included, and at times a second beyond the tolerance. The
/// headers reach the provider in a dictionary that matches names exactly, as a host may pass them: the provider finds
/// its headers under any case itself. A webhook signed with another secret is one the fixture's
/// <see cref="IBillingProviderFixture.SignerWithAnotherSecret"/> signed.
/// </para>
/// <para>
/// A check fails under core BR-01, naming <c>ReadWebhook</c>, when a reading throws, whatever else the check asserts.
/// </para>
/// </remarks>
public abstract class WebhookConformance<TFixture> : ConformanceSuite<TFixture>
    where TFixture : IBillingProviderFixture, new()
{
    private const string ReadWebhook = nameof(IBillingProvider.ReadWebhook);

    private static readonly TimeSpan OneSecond = TimeSpan.FromSeconds(1);

    // A billion and two billion seconds after the Unix epoch, in 2001 and in 2033: years from the clock of any machine
    // the suite runs on, one before it and one after.
    private static readonly DateTimeOffset[] FarFromTheSystemClock =
    [
        DateTimeOffset.FromUnixTimeSeconds(1_000_000_000), DateTimeOffset.FromUnixTimeSeconds(2_000_000_000)
    ];

    private static readonly (string Description, Func<string, string> Recase)[] Cases =
    [
        ("lower", name => name.ToLowerInvariant()),
        ("upper", name => name.ToUpperInvariant()),
        ("mixed", name => string.Concat(name.Select((letter, index) =>
            index % 2 == 0 ? char.ToLowerInvariant(letter) : char.ToUpperInvariant(letter))))
    ];

    /// <summary>
    /// FR-WH-01: a webhook the fixture's signer signed at the check's clock, read with that clock's <c>now</c>, reads
    /// as an event: a subscription event, and a purchase event (core BR-08).
    /// </summary>
    [Fact]
    public Task AWebhookSignedAtNowReadsAsAnEvent() => CheckAsync(check =>
    {
        var kit = new ProviderDriver(check);
        foreach (var (what, body) in Events(kit))
        {
            var source = $"{what} signed by the fixture's signer at now";
            var read = kit.ReadSigned(body, $"for {source}");
            if (read is not WebhookReading.Event)
            {
                Fail(ProviderRules.WebhookSignature, $"{ReadWebhook} to read an event from {source}",
                    $"it read {ProviderDriver.Described(read)}");
            }
        }

        return Task.CompletedTask;
    });

    /// <summary>
    /// FR-WH-02: a webhook whose signature was made with another secret than the provider's reads Invalid (core BR-08).
    /// </summary>
    /// <remarks>
    /// The check fails, naming the kit's signer requirement, when the fixture's
    /// <see cref="IBillingProviderFixture.SignerWithAnotherSecret"/> writes the headers its
    /// <see cref="IBillingProviderFixture.Signer"/> writes for the same body at the same time: it then signs with the
    /// provider's own secret, and nothing was checked.
    /// </remarks>
    [Fact]
    public Task AWebhookSignedWithAnotherSecretIsInvalid() => CheckAsync(check =>
    {
        var kit = new ProviderDriver(check);
        var body = SubscriptionBody(kit);
        var forged = check.Fixture.SignerWithAnotherSecret.Sign(body, kit.Now);
        var genuine = check.Signer.Sign(body, kit.Now);
        if (forged.Count == genuine.Count && forged.All(header =>
                genuine.TryGetValue(header.Key, out var value) && value == header.Value))
        {
            Fail(KitRules.Signer,
                $"the fixture's {nameof(IBillingProviderFixture.SignerWithAnotherSecret)} to sign with a secret that is not its {nameof(IBillingProviderFixture.Signer)}'s",
                "both wrote the same headers for the same body at the same time");
        }

        var source = "a subscription event signed with another secret than the provider's";
        var read = kit.Read(forged, body, kit.Now, $"for {source}");
        if (read is not WebhookReading.Invalid)
        {
            Fail(ProviderRules.WebhookSignature, $"{ReadWebhook} to read Invalid from {source}",
                $"it read {ProviderDriver.Described(read)}");
        }

        return Task.CompletedTask;
    });

    /// <summary>
    /// FR-WH-03: a webhook with no signature header reads Invalid: a signed one sent without the header the signer
    /// names, its other headers kept, and one sent with no header at all (core BR-08).
    /// </summary>
    /// <remarks>
    /// The check fails, naming the kit's signer requirement, when the signer writes no header under its
    /// <see cref="IWebhookSigner.SignatureHeaderName"/>, in any case: there is then no header to leave out.
    /// </remarks>
    [Fact]
    public Task AWebhookWithNoSignatureHeaderIsInvalid() => CheckAsync(check =>
    {
        var kit = new ProviderDriver(check);
        var body = SubscriptionBody(kit);
        var name = check.Signer.SignatureHeaderName;
        var signed = check.Signer.Sign(body, kit.Now);
        var others = signed
            .Where(header => !string.Equals(header.Key, name, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(StringComparer.Ordinal);
        if (others.Count == signed.Count)
        {
            Fail(KitRules.Signer,
                $"the fixture's signer to write the header its {nameof(IWebhookSigner.SignatureHeaderName)} names, '{name}'",
                signed.Count == 0 ? "it wrote no header" : $"it wrote {string.Join(", ", signed.Keys.Order(StringComparer.Ordinal))}");
        }

        foreach (var (headers, how) in new[]
                 {
                     (others, $"without its '{name}' header"), (new Dictionary<string, string>(), "with no header at all")
                 })
        {
            var source = $"a signed subscription event sent {how}";
            var read = kit.Read(headers, body, kit.Now, $"for {source}");
            if (read is not WebhookReading.Invalid)
            {
                Fail(ProviderRules.WebhookSignature, $"{ReadWebhook} to read Invalid from {source}",
                    $"it read {ProviderDriver.Described(read)}");
            }
        }

        return Task.CompletedTask;
    });

    /// <summary>
    /// FR-WH-04: a webhook signed one second more than the declared tolerance before <c>now</c> reads Invalid (core
    /// BR-08).
    /// </summary>
    [Fact]
    public Task AWebhookSignedASecondBeyondTheToleranceBeforeNowIsInvalid() => CheckAsync(check =>
        BeyondTheTolerance(check, before: true));

    /// <summary>
    /// FR-WH-05: a webhook signed one second more than the declared tolerance after <c>now</c> reads Invalid (core
    /// BR-08).
    /// </summary>
    [Fact]
    public Task AWebhookSignedASecondBeyondTheToleranceAfterNowIsInvalid() => CheckAsync(check =>
        BeyondTheTolerance(check, before: false));

    /// <summary>
    /// FR-WH-06: a webhook signed exactly the declared tolerance before <c>now</c>, and one signed exactly the declared
    /// tolerance after it, each reads as an event: the bound itself is within (core BR-08).
    /// </summary>
    [Fact]
    public Task AWebhookSignedExactlyAtTheToleranceReadsAsAnEvent() => CheckAsync(check =>
    {
        var kit = new ProviderDriver(check);
        var tolerance = check.Capabilities.WebhookTolerance;
        foreach (var (signedAt, side) in new[] { (kit.Now - tolerance, "before"), (kit.Now + tolerance, "after") })
        {
            var source = $"a subscription event signed exactly the declared tolerance of {tolerance} {side} now";
            var read = kit.ReadSigned(SubscriptionBody(kit), $"for {source}", signedAt);
            if (read is not WebhookReading.Event)
            {
                Fail(ProviderRules.WebhookSignature, $"{ReadWebhook} to read an event from {source}",
                    $"it read {ProviderDriver.Described(read)}");
            }
        }

        return Task.CompletedTask;
    });

    /// <summary>
    /// FR-WH-07: an authentic webhook whose payload is malformed, the body the stub's
    /// <see cref="IBillingProviderStub.MalformedEventBody"/> builds, signed at <c>now</c>, reads Unreadable, never
    /// Invalid and never an event (core BR-10).
    /// </summary>
    [Fact]
    public Task AnAuthenticWebhookWithAMalformedPayloadIsUnreadable() => CheckAsync(check =>
    {
        var kit = new ProviderDriver(check);
        var source = "the stub's malformed body signed by the fixture's signer at now";
        var read = kit.ReadSigned(check.Stub.MalformedEventBody(), $"for {source}");
        if (read is not WebhookReading.Unreadable)
        {
            Fail(ProviderRules.WebhookReading, $"{ReadWebhook} to read Unreadable from {source}",
                $"it read {ProviderDriver.Described(read)}");
        }

        return Task.CompletedTask;
    });

    /// <summary>
    /// FR-WH-08: a signed webhook reads as the same event whether its header names arrive as the signer wrote them, in
    /// lower case, in upper case or in mixed case, in a dictionary that matches names exactly (core BR-09).
    /// </summary>
    [Fact]
    public Task HeaderNamesMatchInAnyCase() => CheckAsync(check =>
    {
        var kit = new ProviderDriver(check);
        var body = SubscriptionBody(kit);
        var signed = check.Signer.Sign(body, kit.Now);
        var written = kit.Read(signed, body, kit.Now, "for a signed subscription event with the header names the signer wrote");
        var expected = written as WebhookReading.Event ?? throw CheckLifecycle.Failure(
            ProviderRules.WebhookHeaderNames,
            $"{ReadWebhook} to read an event from a signed subscription event with the header names the signer wrote",
            $"it read {ProviderDriver.Described(written)}");

        foreach (var (description, recase) in Cases)
        {
            var headers = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (name, value) in signed)
            {
                headers[recase(name)] = value;
            }

            var read = kit.Read(headers, body, kit.Now, $"for a signed subscription event with its header names in {description} case");
            if (read is not WebhookReading.Event recased || recased.BillingEvent != expected.BillingEvent)
            {
                Fail(ProviderRules.WebhookHeaderNames,
                    $"{ReadWebhook} to read a signed subscription event the same with its header names in {description} case as with the names the signer wrote",
                    read is WebhookReading.Event
                        ? $"it read another event: {ProviderDriver.Described(read)}"
                        : $"it read {ProviderDriver.Described(read)}");
            }
        }

        return Task.CompletedTask;
    });

    /// <summary>
    /// FR-WH-09: with the check's clock set far from the system clock, years before it and then years after it, a
    /// webhook signed at that clock and read with its <c>now</c> reads as an event: the signature's time is checked
    /// against the time the caller passes, never a clock the provider reads (core BR-08).
    /// </summary>
    [Fact]
    public Task AWebhookIsCheckedAgainstTheTimeTheCallerPasses() => CheckAsync(check =>
    {
        var kit = new ProviderDriver(check);
        foreach (var far in FarFromTheSystemClock)
        {
            check.Clock.Set(far);
            var source = $"a subscription event signed at {far:O} and read with that time as now, far from the system clock";
            var read = kit.ReadSigned(SubscriptionBody(kit), $"for {source}");
            if (read is not WebhookReading.Event)
            {
                Fail(ProviderRules.WebhookSignature, $"{ReadWebhook} to read an event from {source}",
                    $"it read {ProviderDriver.Described(read)}");
            }
        }

        return Task.CompletedTask;
    });

    /// <summary>
    /// FR-WH-10: reading a webhook never throws, and always answers Invalid, Unreadable or an event, for any body and
    /// headers the kit sends: the stub's subscription event, purchase event and malformed body, and bodies of the
    /// kit's own that are no event, an empty one included; each signed by the fixture's signer, signed with another
    /// secret, sent with no header, and sent with headers that hold no signature (core BR-01 and BR-10).
    /// </summary>
    [Fact]
    public Task ReadingAWebhookNeverThrows() => CheckAsync(check =>
    {
        var kit = new ProviderDriver(check);
        var name = check.Signer.SignatureHeaderName;
        (string Description, string Body)[] bodies =
        [
            .. Events(kit),
            ("the stub's malformed body", check.Stub.MalformedEventBody()),
            ("an empty body", ""),
            ("the body 'null'", "null"),
            ("the body '[]'", "[]"),
            ("the body '{}'", "{}"),
            ("a body that is no document", "kit: not a webhook {")
        ];
        foreach (var (what, body) in bodies)
        {
            var signed = check.Signer.Sign(body, kit.Now);
            (string Description, IReadOnlyDictionary<string, string> Headers)[] sent =
            [
                ("signed by the fixture's signer", signed),
                ("signed with another secret", check.Fixture.SignerWithAnotherSecret.Sign(body, kit.Now)),
                ("with no header at all", new Dictionary<string, string>()),
                ("with a signature header that holds no signature",
                    new Dictionary<string, string> { [name] = "kit-not-a-signature" }),
                ("with an empty signature header", new Dictionary<string, string> { [name] = "" }),
                ("with the signer's headers, none holding what the signer wrote",
                    signed.Keys.ToDictionary(header => header, _ => "kit-not-a-signature", StringComparer.Ordinal))
            ];
            foreach (var (how, headers) in sent)
            {
                var read = kit.Read(headers, body, kit.Now, $"for {what} {how}");
                if (read is null)
                {
                    Fail(ProviderRules.WebhookReading,
                        $"{ReadWebhook} to answer Invalid, Unreadable or an event for {what} {how}",
                        $"it answered {ProviderDriver.Described(read)}");
                }
            }
        }

        return Task.CompletedTask;
    });

    private static Task BeyondTheTolerance(CheckContext check, bool before)
    {
        var kit = new ProviderDriver(check);
        var tolerance = check.Capabilities.WebhookTolerance;
        var signedAt = before ? kit.Now - tolerance - OneSecond : kit.Now + tolerance + OneSecond;
        var source = $"a subscription event signed one second more than the declared tolerance of {tolerance} {(before ? "before" : "after")} now";
        var read = kit.ReadSigned(SubscriptionBody(kit), $"for {source}", signedAt);
        if (read is not WebhookReading.Invalid)
        {
            Fail(ProviderRules.WebhookSignature, $"{ReadWebhook} to read Invalid from {source}",
                $"it read {ProviderDriver.Described(read)}");
        }

        return Task.CompletedTask;
    }

    // The two events a provider sends, as the stub builds them for this check.
    private static (string Description, string Body)[] Events(ProviderDriver kit) =>
    [
        ("a subscription event", SubscriptionBody(kit)),
        ("a purchase event", kit.Stub.PurchaseEventBody(kit.PurchaseEvent()))
    ];

    private static string SubscriptionBody(ProviderDriver kit) =>
        kit.Stub.SubscriptionEventBody(kit.SubscriptionEvent(kit.TypicalStatus()));
}
