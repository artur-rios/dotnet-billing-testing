namespace ArturRios.Billing.Testing.Tests.Fakes;

/// <summary>
/// A provider whose declaration lists no subscription status: the kit has no declared status to send or report, and
/// its events carry a status of the kit's own.
/// </summary>
public sealed class DocumentsNoSubscriptionStatusFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => base.Capabilities with { SubscriptionStatuses = [] };
}

/// <summary>A provider whose declaration lists no Active status: the kit's events carry the first that is not Canceled.</summary>
public sealed class DocumentsNoActiveSubscriptionFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => base.Capabilities with
    {
        SubscriptionStatuses = [new("canceled", SubscriptionStates.Canceled), new("past_due", SubscriptionStates.PastDue)]
    };
}

/// <summary>A provider whose declaration lists a Canceled status only, which the kit's events then carry.</summary>
public sealed class DocumentsOnlyCanceledSubscriptionsFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => base.Capabilities with
    {
        SubscriptionStatuses = [new("canceled", SubscriptionStates.Canceled)]
    };
}

/// <summary>Its provider reads every subscription its API documents as Active (FR-SU-01).</summary>
public sealed class ReadsEverySubscriptionAsActiveFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ReadsEverySubscriptionAsActive;
}

/// <summary>Its declaration lists a subscription status its provider does not read (FR-SU-01, FR-SU-03).</summary>
public sealed class DeclaresASubscriptionStatusItDoesNotReadFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => base.Capabilities with
    {
        SubscriptionStatuses = [new("paused", SubscriptionStates.Paused), .. base.Capabilities.SubscriptionStatuses]
    };
}

/// <summary>Its signer signs with another secret than its provider's, so no event of the kit's reads as one.</summary>
public sealed class SignsWithAnotherSecretFixture : FakeFixture
{
    public override IWebhookSigner Signer => new FakeSigner("whsec_another");
}

/// <summary>
/// Its provider takes a subscription status its API does not document as active: Active in an event, NotCanceled when
/// asked (UC-04 AF-01, AF-02).
/// </summary>
public sealed class TakesUndocumentedSubscriptionStatusesAsActiveFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.TakesUndocumentedSubscriptionStatusesAsActive;
}

/// <summary>Its provider answers NotCanceled for a subscription its API says is canceled (FR-SU-03).</summary>
public sealed class NeverAnswersCanceledFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.NeverAnswersCanceled;
}

/// <summary>Its provider answers Canceled for a subscription its API says is past due (FR-SU-03).</summary>
public sealed class ReadsAPastDueSubscriptionAsCanceledFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ReadsAPastDueSubscriptionAsCanceled;
}

/// <summary>Its provider reports the catalog plan for a provider id that is not in its plan map (UC-04 AF-03).</summary>
public sealed class GuessesThePlanOfAnUnmappedIdFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.GuessesThePlanOfAnUnmappedId;
}

/// <summary>Its provider reports no scheduled cancellation (FR-SU-06).</summary>
public sealed class IgnoresScheduledCancellationsFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.IgnoresScheduledCancellations;
}

/// <summary>Its provider reports no scheduled cancellation, and its declaration lists no Active status (FR-SU-06).</summary>
public sealed class IgnoresScheduledCancellationsWithNoActiveStatusFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => base.Capabilities with
    {
        SubscriptionStatuses = [new("canceled", SubscriptionStates.Canceled), new("past_due", SubscriptionStates.PastDue)]
    };

    protected override ProviderBreaks Breaks => ProviderBreaks.IgnoresScheduledCancellations;
}

/// <summary>Its provider reports no scheduled cancellation, and its declaration lists a Canceled status only (FR-SU-06).</summary>
public sealed class IgnoresScheduledCancellationsWithOnlyCanceledFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => base.Capabilities with
    {
        SubscriptionStatuses = [new("canceled", SubscriptionStates.Canceled)]
    };

    protected override ProviderBreaks Breaks => ProviderBreaks.IgnoresScheduledCancellations;
}

/// <summary>Its provider reports no scheduled cancellation, and its declaration lists no status at all (FR-SU-06).</summary>
public sealed class IgnoresScheduledCancellationsWithNoStatusFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => base.Capabilities with { SubscriptionStatuses = [] };

    protected override ProviderBreaks Breaks => ProviderBreaks.IgnoresScheduledCancellations;
}

/// <summary>Its provider reports a scheduled cancellation a day after the time its API gave (FR-SU-06).</summary>
public sealed class ReportsAnotherCancellationTimeFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ReportsAnotherCancellationTime;
}

/// <summary>Its provider reports a subscription as set to cancel, without the time its API gave (FR-SU-06).</summary>
public sealed class SetsToCancelWithoutSayingWhenFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.SetsToCancelWithoutSayingWhen;
}

/// <summary>Its provider reads an event about a subscription as an event about nothing (FR-SU-01).</summary>
public sealed class DropsTheSubscriptionOfAnEventFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.DropsTheSubscriptionOfAnEvent;
}

/// <summary>Its provider asks its API to move a subscription to a plan code that is not in its plan map (UC-04 AF-04).</summary>
public sealed class ChangesToUnmappedPlansFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ChangesToUnmappedPlans;
}

/// <summary>Its provider cancels at once, whatever timing it was asked (UC-04 AF-07).</summary>
public sealed class CancelsImmediatelyWhateverTheTimingFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.CancelsImmediatelyWhateverTheTiming;
}

/// <summary>Its provider asks its API to cancel without saying when (UC-04 AF-07).</summary>
public sealed class SendsNoCancellationTimingFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.SendsNoCancellationTiming;
}

/// <summary>Its provider answers a cancellation without calling its API (UC-04 AF-07).</summary>
public sealed class AnswersCancellationsLocallyFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.AnswersCancellationsLocally;
}

/// <summary>Its provider throws when asked to cancel at the end of the period (UC-04 AF-06).</summary>
public sealed class ThrowsOnAPeriodEndCancellationFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ThrowsOnAPeriodEndCancellation;
}
