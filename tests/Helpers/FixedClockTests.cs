namespace ArturRios.Billing.Testing.Tests.Helpers;

[Trait("Category", "Unit")]
public class FixedClockTests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void GivenATime_WhenTheClockIsCreated_ThenNowIsThatTime()
    {
        // Given / When
        var clock = new FixedClock(Noon);

        // Then
        Assert.Equal(Noon, clock.Now);
        Assert.Equal(Noon, clock.GetUtcNow());
    }

    [Fact]
    public void GivenAClock_WhenItIsSetToAnotherTime_ThenNowIsTheNewTime()
    {
        // Given
        var clock = new FixedClock(Noon);
        var evening = Noon.AddHours(7);

        // When
        clock.Set(evening);

        // Then
        Assert.Equal(evening, clock.Now);
    }

    [Fact]
    public void GivenAClock_WhenItIsMovedByADuration_ThenNowMovesByExactlyThatDuration()
    {
        // Given
        var clock = new FixedClock(Noon);

        // When
        clock.Advance(TimeSpan.FromSeconds(301));

        // Then
        Assert.Equal(Noon.AddSeconds(301), clock.Now);
    }

    [Fact]
    public void GivenAClock_WhenItIsMovedByANegativeDuration_ThenNowMovesBack()
    {
        // Given
        var clock = new FixedClock(Noon);

        // When
        clock.Advance(TimeSpan.FromMinutes(-5));

        // Then
        Assert.Equal(Noon.AddMinutes(-5), clock.Now);
    }

    [Fact]
    public void GivenAClockSetWithAnOffset_WhenUtcNowIsRead_ThenItIsTheSameInstantInUtc()
    {
        // Given
        var saoPaulo = new DateTimeOffset(2026, 12, 12, 9, 0, 0, TimeSpan.FromHours(-3));
        var clock = new FixedClock(saoPaulo);

        // When
        var utc = clock.GetUtcNow();

        // Then
        Assert.Equal(saoPaulo, clock.Now);
        Assert.Equal(TimeSpan.Zero, utc.Offset);
        Assert.Equal(Noon, utc);
    }

    [Fact]
    public async Task GivenAClock_WhenTheSystemClockMoves_ThenNowDoesNot()
    {
        // Given
        var clock = new FixedClock(Noon);

        // When
        await Task.Delay(20, TestContext.Current.CancellationToken);

        // Then
        Assert.Equal(Noon, clock.Now);
        Assert.Equal(Noon, clock.GetUtcNow());
    }

    [Fact]
    public void GivenAClock_WhenItsTimeZoneIsRead_ThenItIsUtcAndNotTheMachines()
    {
        // Given / When
        var clock = new FixedClock(Noon);

        // Then
        Assert.Equal(TimeZoneInfo.Utc, clock.LocalTimeZone);
    }
}
