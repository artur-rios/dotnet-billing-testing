using ArturRios.Billing.Gateway;
using Xunit;
using Xunit.Sdk;

namespace ArturRios.Billing.Testing;

/// <summary>
/// The notification suite for a gateway package: the gateway accepts only verified notifications, within the declared
/// tolerance, maps each declared kind to its neutral type with the company's event id and the object it names, refuses
/// what it cannot verify or parse, and ignores the kind it does not map (core BR-39, BR-40 and BR-46).
/// </summary>
/// <typeparam name="TFixture">The gateway package's fixture, created afresh for every check.</typeparam>
/// <remarks>
/// Derive it once per fixture in the package's test project; xUnit runs every check. The kit builds each body with the
/// stub's <see cref="IPaymentGatewayStub.NotificationBody"/>, signs it with the fixture's signer at the check's clock,
/// and reads it at that clock's <c>now</c>. Every read must return a result and, unless the declaration says the
/// package verifies by reading the object back, must not call the stub.
/// </remarks>
public abstract class GatewayNotificationConformance<TFixture> : GatewayConformanceSuite<TFixture>
    where TFixture : IPaymentGatewayFixture, new()
{
    private static readonly GatewayEventTypes[] DisputeTypes =
        [GatewayEventTypes.DisputeOpened, GatewayEventTypes.DisputeUpdated, GatewayEventTypes.DisputeClosed];

    private static readonly GatewayEventTypes[] CardSavingTypes =
        [GatewayEventTypes.MethodSaved, GatewayEventTypes.MethodSaveFailed];

    /// <summary>
    /// FR-GW-01: a signed notification of each declared kind is Accepted with its declared type, the company's event
    /// id, the object's id and the reference the kit set (core BR-39, BR-40 and BR-46).
    /// </summary>
    [Fact]
    public Task EveryDeclaredKindIsAcceptedAsItsType() => CheckAsync(async check =>
    {
        var kit = new Notifications(check);
        foreach (var kind in check.Capabilities.NotificationKinds)
        {
            var sent = kit.Of(kind);
            var result = await kit.ReadAsync(kit.Signed(sent));
            var read = result is { Outcome: NotificationOutcomes.Accepted, Event: { } accepted } &&
                       accepted.Type == kind.Type
                ? accepted
                : throw CheckLifecycle.Failure(GatewayRules.Notification,
                    $"a {kind.Kind} notification to be Accepted as {kind.Type}", $"it was {Describe(result)}");

            if (read.EventId != sent.EventId)
            {
                Fail(GatewayRules.EventId, $"a {kind.Kind} notification to be Accepted with the company's event id {sent.EventId}",
                    $"it carries {read.EventId}");
            }

            if (read.ObjectId != sent.ObjectId || read.Reference != sent.Reference)
            {
                Fail(GatewayRules.EventObject,
                    $"a {kind.Kind} notification to name the object {sent.ObjectId} and the reference {sent.Reference}",
                    $"it names {read.ObjectId} and {read.Reference ?? "no reference"}");
            }
        }
    });

    /// <summary>
    /// FR-GW-02: a notification signed just within the declared tolerance, on either side of <c>now</c>, is Accepted,
    /// and one signed just beyond it is Refused (core BR-39).
    /// </summary>
    [Fact]
    public Task NotificationsAreReadOnlyWithinTheTolerance() => CheckAsync(async check =>
    {
        var kit = new Notifications(check);
        var tolerance = (long)check.Capabilities.NotificationTolerance.TotalSeconds;
        foreach (var (seconds, accepted) in new[] { (tolerance + 1, false), (tolerance - 1, true) })
        {
            foreach (var (sign, side) in new[] { (-1, "before"), (1, "after") })
            {
                var at = kit.Now.AddSeconds(sign * seconds);
                var result = await kit.ReadAsync(kit.Signed(kit.Of(kit.FirstKind), at));
                var expected = accepted ? NotificationOutcomes.Accepted : NotificationOutcomes.Refused;
                if (result.Outcome != expected)
                {
                    Fail(GatewayRules.Notification,
                        $"a notification signed {seconds} seconds {side} now to be {expected}, the tolerance being {tolerance} seconds",
                        $"it was {Describe(result)}");
                }
            }
        }
    });

    /// <summary>
    /// FR-GW-02: a notification carrying another body's signature, or no signature header, is Refused (core BR-39).
    /// </summary>
    [Fact]
    public Task BadlySignedNotificationsAreRefused() => CheckAsync(async check =>
    {
        var kit = new Notifications(check);
        var body = check.Stub.NotificationBody(kit.Of(kit.FirstKind));
        var other = check.Stub.NotificationBody(kit.Of(kit.FirstKind));
        foreach (var (notification, description) in new[]
                 {
                     (new GatewayNotification { Headers = check.Signer.Sign(other, kit.Now), Body = body },
                         "with a signature for another body"),
                     (new GatewayNotification { Headers = new Dictionary<string, string>(), Body = body },
                         "with no signature header")
                 })
        {
            var result = await kit.ReadAsync(notification);
            if (result.Outcome != NotificationOutcomes.Refused)
            {
                Fail(GatewayRules.Notification, $"a notification {description} to be Refused",
                    $"it was {Describe(result)}");
            }
        }
    });

    /// <summary>FR-GW-03: a verified notification whose body cannot be parsed is Refused (core BR-39).</summary>
    [Fact]
    public Task UnreadableVerifiedBodiesAreRefused() => CheckAsync(async check =>
    {
        var kit = new Notifications(check);
        var result = await kit.ReadAsync(kit.SignedBody("kit: not a notification {"));
        if (result.Outcome != NotificationOutcomes.Refused)
        {
            Fail(GatewayRules.Notification, "a signed notification whose body cannot be parsed to be Refused",
                $"it was {Describe(result)}");
        }
    });

    /// <summary>FR-GW-04: a verified notification of the declared unmapped kind is Ignored (core BR-39).</summary>
    [Fact]
    public Task TheUnmappedKindIsIgnored() => CheckAsync(async check =>
    {
        var kit = new Notifications(check);
        var unmapped = check.Capabilities.UnmappedKind;
        var sent = new StubNotification(unmapped, kit.Next("event"), kit.Next("object"), kit.Now)
        {
            Reference = kit.Next("reference")
        };
        var result = await kit.ReadAsync(kit.Signed(sent));
        if (result.Outcome != NotificationOutcomes.Ignored)
        {
            Fail(GatewayRules.Notification, $"a signed notification of the unmapped kind {unmapped} to be Ignored",
                $"it was {Describe(result)}");
        }
    });

    /// <summary>
    /// FR-GW-05: a notification whose header names arrive in upper or lower case is still read as Accepted
    /// (core BR-39).
    /// </summary>
    [Fact]
    public Task HeaderNamesMatchInAnyCase() => CheckAsync(async check =>
    {
        var kit = new Notifications(check);
        foreach (var (recase, description) in new (Func<string, string>, string)[]
                 {
                     (name => name.ToUpperInvariant(), "in upper case"), (name => name.ToLowerInvariant(), "in lower case")
                 })
        {
            var signed = kit.Signed(kit.Of(kit.FirstKind));
            var result = await kit.ReadAsync(signed with
            {
                Headers = signed.Headers.ToDictionary(header => recase(header.Key), header => header.Value)
            });
            if (result.Outcome != NotificationOutcomes.Accepted)
            {
                Fail(GatewayRules.Notification, $"a notification whose header names arrive {description} to be Accepted",
                    $"it was {Describe(result)}");
            }
        }
    });

    /// <summary>FR-GW-06: the same notification, read twice, gives the same event id (core BR-40).</summary>
    [Fact]
    public Task ReadingTwiceGivesTheSameEventId() => CheckAsync(async check =>
    {
        var kit = new Notifications(check);
        var notification = kit.Signed(kit.Of(kit.FirstKind));
        var first = await kit.ReadAsync(notification);
        var second = await kit.ReadAsync(notification);
        if (first.Event?.EventId is not { } id || second.Event?.EventId != id)
        {
            Fail(GatewayRules.EventId, "the same notification, read twice, to give the same event id",
                $"it gave {first.Event?.EventId ?? "none"} then {second.Event?.EventId ?? "none"}");
        }
    });

    /// <summary>
    /// FR-GW-07: reading a notification, whatever it carries, never throws, and never calls the stub unless the
    /// declaration says the package verifies by reading the object back (core BR-39).
    /// </summary>
    [Fact]
    public Task ReadingNeverThrowsNorCallsTheCompany() => CheckAsync(async check =>
    {
        var kit = new Notifications(check);
        var header = check.Signer.SignatureHeaderName;
        GatewayNotification[] notifications =
        [
            kit.Signed(kit.Of(kit.FirstKind)),
            kit.SignedBody(""),
            kit.SignedBody("null"),
            kit.SignedBody("[]"),
            kit.SignedBody("kit: not a notification {"),
            new() { Headers = new Dictionary<string, string> { [header] = "kit-not-a-signature" }, Body = "{}" },
            new() { Headers = new Dictionary<string, string>(), Body = "" }
        ];
        foreach (var notification in notifications)
        {
            await kit.ReadAsync(notification);
        }
    });

    /// <summary>
    /// FR-GW-08: a notification of a declared dispute kind is Accepted naming the disputed payment, with the dispute's
    /// own id and, for DisputeClosed, how it ended, sent both Won and Lost (core FR-GN-09); and one of a declared
    /// card-saving kind is Accepted as MethodSaved or MethodSaveFailed naming the card confirmation (core BR-46).
    /// </summary>
    [Fact]
    public Task DisputeAndCardSavingEventsNameTheirObjects() => CheckAsync(async check =>
    {
        var kit = new Notifications(check);
        foreach (var kind in check.Capabilities.NotificationKinds.Where(kind =>
                     DisputeTypes.Contains(kind.Type) || CardSavingTypes.Contains(kind.Type)))
        {
            GatewayDisputeOutcomes?[] outcomes = kind.Type == GatewayEventTypes.DisputeClosed
                ? [GatewayDisputeOutcomes.Won, GatewayDisputeOutcomes.Lost]
                : [null];
            foreach (var outcome in outcomes)
            {
                var sent = kit.Of(kind) with { DisputeOutcome = outcome };
                var result = await kit.ReadAsync(kit.Signed(sent));
                var dispute = DisputeTypes.Contains(kind.Type);
                if (result is not { Outcome: NotificationOutcomes.Accepted, Event: { } read } ||
                    read.Type != kind.Type || read.ObjectId != sent.ObjectId || read.DisputeId != sent.DisputeId ||
                    read.DisputeOutcome != sent.DisputeOutcome)
                {
                    Fail(GatewayRules.EventObject,
                        dispute
                            ? $"a {kind.Kind} notification to be Accepted as {kind.Type} naming the disputed payment {sent.ObjectId}, with the dispute's id {sent.DisputeId}{Ended(sent.DisputeOutcome)}"
                            : $"a {kind.Kind} notification to be Accepted as {kind.Type} naming the confirmation {sent.ObjectId}",
                        result.Event is { } named
                            ? $"it named {named.ObjectId}{(dispute ? $" with {named.DisputeId}{Ended(named.DisputeOutcome)}" : "")} as {named.Type}"
                            : $"it was {Describe(result)}");
                }
            }
        }
    });

    private static string Ended(GatewayDisputeOutcomes? outcome) =>
        outcome is { } ended ? $", that ended {ended}" : "";

    private static string Describe(NotificationResult result) => result.Event is { } read
        ? $"{result.Outcome} as {read.Type}"
        : $"{result.Outcome}";

    /// <summary>Builds, signs and reads the notifications of one check.</summary>
    private sealed class Notifications(GatewayCheckContext check)
    {
        private readonly string _suffix = check.Prefix[4..].ToLowerInvariant();
        private int _next;

        public DateTimeOffset Now => check.Clock.GetUtcNow();

        public DocumentedNotificationKind FirstKind => check.Capabilities.NotificationKinds[0];

        public string Next(string kind) => $"kit_{kind}_{_suffix}_{++_next}";

        public StubNotification Of(DocumentedNotificationKind kind) =>
            new(kind.Kind, Next("event"), Next(ObjectKind(kind.Type)), Now)
            {
                Reference = Next("reference"),
                DisputeId = DisputeTypes.Contains(kind.Type) ? Next("dispute") : null,
                DisputeOutcome = kind.Type == GatewayEventTypes.DisputeClosed ? GatewayDisputeOutcomes.Lost : null
            };

        public GatewayNotification Signed(StubNotification notification, DateTimeOffset? at = null) =>
            SignedBody(check.Stub.NotificationBody(notification), at);

        public GatewayNotification SignedBody(string body, DateTimeOffset? at = null) =>
            new() { Headers = check.Signer.Sign(body, at ?? Now), Body = body };

        public async Task<NotificationResult> ReadAsync(GatewayNotification notification)
        {
            var mark = check.Stub.Calls.Count;
            NotificationResult result;
            try
            {
                result = await check.Gateway.ReadNotificationAsync(notification, Now, check.CancellationToken);
            }
            catch (Exception exception) when (exception is not FailException)
            {
                throw CheckLifecycle.Failure(GatewayRules.Notification, "reading a notification to answer a result",
                    $"it threw {exception.GetType().Name}: {exception.Message}");
            }

            if (!check.Capabilities.VerifiesByReadingBack && check.Stub.Calls.Skip(mark).ToList() is { Count: > 0 } calls)
            {
                throw CheckLifecycle.Failure(GatewayRules.Notification,
                    "reading a notification to call no stub, the declaration saying the package does not verify by reading back",
                    $"the stub received {string.Join(", ", calls.Select(call => call.Operation))}");
            }

            return result;
        }

        private static string ObjectKind(GatewayEventTypes type) => type switch
        {
            GatewayEventTypes.RefundSucceeded or GatewayEventTypes.RefundFailed => "refund",
            GatewayEventTypes.MethodSaved or GatewayEventTypes.MethodSaveFailed => "confirmation",
            GatewayEventTypes.MethodUpdated or GatewayEventTypes.MethodRemoved => "method",
            _ => "payment"
        };
    }
}
