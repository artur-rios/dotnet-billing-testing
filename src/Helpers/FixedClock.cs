namespace ArturRios.Billing.Testing;

/// <summary>
/// A clock that reads only the time a test sets, so a check can place a webhook's timestamp at an exact distance from
/// <c>now</c>. It never reads the system clock.
/// </summary>
/// <remarks>
/// It is a <see cref="TimeProvider"/>, so a provider that takes one can be given it, and its time zone is UTC whatever
/// the machine's is. It is not meant for timers: <see cref="TimeProvider.CreateTimer"/> still runs on real time.
/// </remarks>
public sealed class FixedClock : TimeProvider
{
    private readonly Lock _gate = new();
    private DateTimeOffset _now;

    /// <summary>Creates a clock set to <paramref name="now"/>.</summary>
    /// <param name="now">The time the clock reads until it is set or moved.</param>
    public FixedClock(DateTimeOffset now) => _now = now;

    /// <summary>The time the clock reads, with the offset it was set with.</summary>
    public DateTimeOffset Now
    {
        get
        {
            lock (_gate)
            {
                return _now;
            }
        }
    }

    /// <summary>UTC, whatever the machine's time zone is.</summary>
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    /// <summary>The time the clock reads, as the same instant in UTC.</summary>
    /// <returns><see cref="Now"/> with a zero offset.</returns>
    public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();

    /// <summary>Sets the clock to another time.</summary>
    /// <param name="now">The time the clock reads from now on.</param>
    public void Set(DateTimeOffset now)
    {
        lock (_gate)
        {
            _now = now;
        }
    }

    /// <summary>Moves the clock by a duration: forward when it is positive, back when it is negative.</summary>
    /// <param name="duration">How far to move the clock.</param>
    public void Advance(TimeSpan duration)
    {
        lock (_gate)
        {
            _now = _now.Add(duration);
        }
    }
}
