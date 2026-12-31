using System.Reflection;
using System.Runtime.CompilerServices;

namespace ArturRios.Billing.Testing.Tests.Fakes;

/// <summary>
/// Prices the library's constructors refuse, made around them. <see cref="PriceAmount"/> takes no negative amount and
/// no currency code that is not three letters, and <see cref="Price"/> none without an amount or with two in one
/// currency, so a package cannot answer one by mistake: only an object created without its constructor, as a
/// serializer that skips constructors creates it, holds such values. The fake provider answers them to prove that the
/// price checks see each, should the library ever let one through.
/// </summary>
internal static class ForgedPrices
{
    /// <summary>An amount with exactly these values, unchecked.</summary>
    public static PriceAmount Amount(long amount, string? currencyCode)
    {
        var forged = (PriceAmount)RuntimeHelpers.GetUninitializedObject(typeof(PriceAmount));
        Set(forged, nameof(PriceAmount.Amount), amount);
        Set(forged, nameof(PriceAmount.CurrencyCode), currencyCode);
        return forged;
    }

    /// <summary>A price with exactly these amounts, unchecked: none, a null, or two in the same currency.</summary>
    public static Price Price(string code, BillingCycles? cycle, IReadOnlyList<PriceAmount?>? amounts)
    {
        var forged = (Price)RuntimeHelpers.GetUninitializedObject(typeof(Price));
        Set(forged, nameof(Billing.Price.Code), code);
        Set(forged, nameof(Billing.Price.Cycle), cycle);
        Set(forged, nameof(Billing.Price.Amounts), amounts);
        return forged;
    }

    // A get-only auto-property's value, written to the field the compiler backs it with.
    private static void Set(object target, string property, object? value) =>
        (target.GetType().GetField($"<{property}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
         ?? throw new InvalidOperationException($"{target.GetType().Name}.{property} has no backing field to forge."))
        .SetValue(target, value);
}
