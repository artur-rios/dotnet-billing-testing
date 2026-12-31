namespace ArturRios.Billing.Testing.Tests.Fakes;

/// <summary>A provider that opens embedded checkouts only, with a client secret, as it declares.</summary>
public sealed class EmbeddedCheckoutFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities =>
        base.Capabilities with { Styles = new HashSet<CheckoutStyles> { CheckoutStyles.Embedded } };
}

/// <summary>A provider that opens embedded checkouts only, with an address and no client secret, as it declares.</summary>
public sealed class EmbeddedWithAUrlFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities =>
        base.Capabilities with { Styles = new HashSet<CheckoutStyles> { CheckoutStyles.Embedded } };

    protected override ProviderBreaks Breaks => ProviderBreaks.EmbedsWithAUrl;
}

/// <summary>A provider that opens checkouts in both styles, as it declares.</summary>
public sealed class HostedAndEmbeddedFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => base.Capabilities with
    {
        Styles = new HashSet<CheckoutStyles> { CheckoutStyles.Embedded, CheckoutStyles.Hosted }
    };
}

/// <summary>
/// A provider whose declaration lists no expired and no paid checkout status, so the kit has no such checkout to
/// cancel: its provider would cancel an expired one, and the check of FR-CK-12 has nothing to hold it to.
/// </summary>
public sealed class DocumentsOnlyOpenCheckoutsFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities =>
        base.Capabilities with { CheckoutStatuses = [new("open", CheckoutStates.Open)] };

    protected override ProviderBreaks Breaks => ProviderBreaks.CancelsExpiredCheckouts;
}

/// <summary>
/// A provider whose declaration lists no open checkout status, so the kit has no open checkout to cancel: declared
/// able to cancel, its provider cancels none, and the check of FR-CK-10 has nothing to hold it to.
/// </summary>
public sealed class DocumentsNoOpenCheckoutFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => base.Capabilities with
    {
        CheckoutStatuses = [new("complete", CheckoutStates.Paid), new("expired", CheckoutStates.Expired)]
    };

    protected override ProviderBreaks Breaks => ProviderBreaks.CannotCancelCheckout;
}

/// <summary>Its provider opens a hosted checkout with a client secret and no address (FR-CK-01).</summary>
public sealed class OpensHostedCheckoutsWithoutAUrlFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.OpensHostedCheckoutsWithoutAUrl;
}

/// <summary>Declared to open both styles, its provider opens hosted checkouts only (FR-CK-02).</summary>
public sealed class DeclaresAStyleItDoesNotOpenFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => base.Capabilities with
    {
        Styles = new HashSet<CheckoutStyles> { CheckoutStyles.Hosted, CheckoutStyles.Embedded }
    };

    protected override IReadOnlyCollection<CheckoutStyles> SupportedStyles => [CheckoutStyles.Hosted];
}

/// <summary>Declared to open hosted checkouts only, its provider opens embedded ones too (UC-03 AF-01).</summary>
public sealed class OpensAnUndeclaredStyleFixture : FakeFixture
{
    protected override IReadOnlyCollection<CheckoutStyles> SupportedStyles =>
        [CheckoutStyles.Hosted, CheckoutStyles.Embedded];
}

/// <summary>Its provider calls its API before refusing a request the library refuses (UC-03 AF-01 to AF-05, AF-08).</summary>
public sealed class CallsBeforeRefusingRequestsFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.CallsBeforeRefusingRequests;
}

/// <summary>Its provider refuses what the library refuses with a code of its own (UC-03 AF-07).</summary>
public sealed class RefusesWithItsOwnCodesFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.RefusesWithItsOwnCodes;
}

/// <summary>Its provider opens a checkout whose coupon code is not in its coupon map, without the coupon (UC-03 AF-02).</summary>
public sealed class IgnoresUnknownCouponsFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.IgnoresUnknownCoupons;
}

/// <summary>Its provider takes a reference of 201 characters (UC-03 AF-03).</summary>
public sealed class AcceptsA201CharacterReferenceFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.AcceptsA201CharacterReference;
}

/// <summary>Its provider takes a quantity of zero (UC-03 AF-04).</summary>
public sealed class AcceptsAQuantityOfZeroFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.AcceptsAQuantityOfZero;
}

/// <summary>Its provider opens a checkout for a plan or product code that is not in its plan map (UC-03 AF-05).</summary>
public sealed class SellsUnmappedCodesFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.SellsUnmappedCodes;
}

/// <summary>Its provider refuses a product code that is not in its plan map as an unknown plan (UC-03 AF-05).</summary>
public sealed class ReportsAnUnknownProductAsAnUnknownPlanFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ReportsAnUnknownProductAsAnUnknownPlan;
}

/// <summary>Its provider checks no customer email (UC-03 AF-08).</summary>
public sealed class SkipsEmailValidationFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.SkipsEmailValidation;
}

/// <summary>Its provider refuses every customer email as malformed (UC-03 AF-08).</summary>
public sealed class RefusesEveryEmailFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.RefusesEveryEmail;
}

/// <summary>Its provider sends its API no customer email (UC-03 AF-08).</summary>
public sealed class DropsTheCustomerEmailFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.DropsTheCustomerEmail;
}

/// <summary>Its provider sends its API another email than the customer's (UC-03 AF-08).</summary>
public sealed class SendsAnotherEmailFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.SendsAnotherEmail;
}

/// <summary>Its provider reads every checkout its API documents as Open (FR-CK-08).</summary>
public sealed class ReadsEveryCheckoutAsOpenFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ReadsEveryCheckoutAsOpen;
}

/// <summary>Its provider reports a checkout's status in upper case, not as its API wrote it (FR-CK-08).</summary>
public sealed class NormalizesRawStatusesFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.NormalizesRawStatuses;
}

/// <summary>Its declaration lists a checkout status its provider does not read (FR-CK-08).</summary>
public sealed class DeclaresAStatusItDoesNotReadFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => base.Capabilities with
    {
        CheckoutStatuses = [.. base.Capabilities.CheckoutStatuses, new("pending", CheckoutStates.Processing)]
    };
}

/// <summary>Its provider reads a checkout status its API does not document as Open (UC-03 AF-06).</summary>
public sealed class GuessesUndocumentedStatusesFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.GuessesUndocumentedStatuses;
}

/// <summary>Its provider answers a checkout status its API does not document Rejected (UC-03 AF-06).</summary>
public sealed class RejectsUndocumentedStatusesFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.RejectsUndocumentedStatuses;
}

/// <summary>Its provider throws on a checkout status its API does not document (UC-03 AF-07).</summary>
public sealed class ThrowsOnUndocumentedStatusesFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.ThrowsOnUndocumentedStatuses;
}

/// <summary>Declared unable to cancel a checkout, its provider cancels an open one (FR-CK-11).</summary>
public sealed class DeclaredUnableToCancelButCancelsFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => base.Capabilities with { CanCancelCheckout = false };
}

/// <summary>
/// Declared unable to cancel a checkout, its provider answers NotCancelable with an expiry of its own, not the one its
/// API gave (FR-CK-11).
/// </summary>
public sealed class InventsTheExpiryFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => base.Capabilities with { CanCancelCheckout = false };

    protected override ProviderBreaks Breaks => ProviderBreaks.CannotCancelAndInventsTheExpiry;
}

/// <summary>Its provider cancels a checkout that had already expired, and answers Canceled (FR-CK-12).</summary>
public sealed class CancelsExpiredCheckoutsFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.CancelsExpiredCheckouts;
}

/// <summary>Its provider cancels a checkout that had already been paid, and answers Canceled (FR-CK-13).</summary>
public sealed class CancelsPaidCheckoutsFixture : FakeFixture
{
    protected override ProviderBreaks Breaks => ProviderBreaks.CancelsPaidCheckouts;
}

/// <summary>
/// Declared unable to cancel a checkout, its provider answers NotCancelable without looking at the checkout's status,
/// expired and paid ones included (FR-CK-12, FR-CK-13).
/// </summary>
public sealed class NotCancelableWhateverTheStatusFixture : FakeFixture
{
    public override ProviderCapabilities Capabilities => base.Capabilities with { CanCancelCheckout = false };

    protected override ProviderBreaks Breaks => ProviderBreaks.CannotCancelWhateverTheStatus;
}
