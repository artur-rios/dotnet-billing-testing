namespace ArturRios.Billing.Testing;

/// <summary>
/// Makes the sentinel values of one check: the customer, subscription and checkout ids, the references, the keys and
/// the secrets it uses, each distinctive and made once, so that one found in a log line is known to have leaked.
/// </summary>
/// <remarks>
/// A value reads <c>kit_{kind}_{tag}_{number}</c>: the word of its kind (<c>customer</c>, <c>subscription</c>,
/// <c>checkout</c>, <c>reference</c>, <c>key</c> or <c>secret</c>), the tag of the check it was made for, and a number
/// that grows with every value made. Two checks with different tags never make the same value, so a leaked one names
/// the check that leaked it. Safe to use from several threads.
/// </remarks>
public sealed class Sentinels
{
    private static readonly (SentinelKinds Kind, string Word)[] Words =
    [
        (SentinelKinds.CustomerId, "customer"),
        (SentinelKinds.SubscriptionId, "subscription"),
        (SentinelKinds.CheckoutId, "checkout"),
        (SentinelKinds.Reference, "reference"),
        (SentinelKinds.Key, "key"),
        (SentinelKinds.Secret, "secret")
    ];

    private readonly Lock _gate = new();
    private readonly List<Sentinel> _made = [];
    private int _next;

    /// <summary>Creates the sentinels of a check, with a tag made for it.</summary>
    public Sentinels() : this(Guid.NewGuid().ToString("N")[..8])
    {
    }

    /// <summary>Creates the sentinels of a check, with the tag every value carries.</summary>
    /// <param name="tag">What tells this check's values from another's: unique to the check.</param>
    /// <exception cref="ArgumentException">The tag is empty or white space.</exception>
    public Sentinels(string tag)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tag);
        Tag = tag;
    }

    /// <summary>What tells this check's values from another's.</summary>
    public string Tag { get; }

    /// <summary>Every sentinel made so far, in the order it was made.</summary>
    public IReadOnlyList<Sentinel> Made
    {
        get
        {
            lock (_gate)
            {
                return [.. _made];
            }
        }
    }

    /// <summary>Makes a sentinel value no other call, and no other check, makes.</summary>
    /// <param name="kind">What the value stands for.</param>
    /// <returns>The value, which <see cref="Made"/> lists from now on.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not one <see cref="SentinelKinds"/> defines.</exception>
    public string Next(SentinelKinds kind)
    {
        var index = Array.FindIndex(Words, word => word.Kind == kind);
        return index < 0
            ? throw new ArgumentOutOfRangeException(nameof(kind), kind, "The kind is not one SentinelKinds defines.")
            : Next(Words[index].Word);
    }

    // A value unique to the check, of a kind named by its word: a sentinel when the word is a sentinel kind's, and
    // otherwise one of the other values a check makes (an event id, a status, a plan code), which a log line may
    // carry. They share one numbering.
    internal string Next(string kind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        lock (_gate)
        {
            var value = $"kit_{kind}_{Tag}_{++_next}";
            if (Array.FindIndex(Words, word => word.Word == kind) is >= 0 and var index)
            {
                _made.Add(new Sentinel(Words[index].Kind, value));
            }

            return value;
        }
    }
}
