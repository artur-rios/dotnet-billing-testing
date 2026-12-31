namespace ArturRios.Billing.Testing.Tests.Helpers;

[Trait("Category", "Unit")]
public class SentinelsTests
{
    public static TheoryData<SentinelKinds, string> Kinds => new()
    {
        { SentinelKinds.CustomerId, "kit_customer_abcdef12_1" },
        { SentinelKinds.SubscriptionId, "kit_subscription_abcdef12_1" },
        { SentinelKinds.CheckoutId, "kit_checkout_abcdef12_1" },
        { SentinelKinds.Reference, "kit_reference_abcdef12_1" },
        { SentinelKinds.Key, "kit_key_abcdef12_1" },
        { SentinelKinds.Secret, "kit_secret_abcdef12_1" }
    };

    [Theory]
    [MemberData(nameof(Kinds))]
    public void GivenAKind_WhenASentinelIsMade_ThenItCarriesTheKindsWordTheTagAndItsNumber(SentinelKinds kind,
        string expected)
    {
        // Given
        var sentinels = new Sentinels("abcdef12");

        // When
        var value = sentinels.Next(kind);

        // Then
        Assert.Equal(expected, value);
        Assert.Equal([new Sentinel(kind, expected)], sentinels.Made);
    }

    [Fact]
    public void GivenEveryKind_WhenTheKindsAreListed_ThenThereIsOneForEachValueTheRuleForbids()
    {
        // When / Then: FR-LG-02's customer, subscription and checkout ids, references, keys and secrets
        Assert.Equal(
        [
            SentinelKinds.CustomerId, SentinelKinds.SubscriptionId, SentinelKinds.CheckoutId, SentinelKinds.Reference,
            SentinelKinds.Key, SentinelKinds.Secret
        ], Enum.GetValues<SentinelKinds>());
    }

    [Fact]
    public void GivenSeveralSentinels_WhenTheyAreMade_ThenEachIsNewAndTheyAreListedInOrder()
    {
        // Given
        var sentinels = new Sentinels("abcdef12");

        // When
        var first = sentinels.Next(SentinelKinds.Key);
        var second = sentinels.Next(SentinelKinds.Key);
        var third = sentinels.Next(SentinelKinds.SubscriptionId);

        // Then
        Assert.Equal("kit_key_abcdef12_1", first);
        Assert.Equal("kit_key_abcdef12_2", second);
        Assert.Equal("kit_subscription_abcdef12_3", third);
        Assert.Equal(
        [
            new Sentinel(SentinelKinds.Key, first), new Sentinel(SentinelKinds.Key, second),
            new Sentinel(SentinelKinds.SubscriptionId, third)
        ], sentinels.Made);
    }

    [Fact]
    public void GivenNoSentinelMade_WhenTheyAreListed_ThenThereIsNone()
    {
        // Given
        var sentinels = new Sentinels("abcdef12");

        // When / Then
        Assert.Empty(sentinels.Made);
        Assert.Equal("abcdef12", sentinels.Tag);
    }

    [Fact]
    public void GivenTwoChecks_WhenEachMakesItsSentinels_ThenNoValueIsSharedAndEachNamesItsCheck()
    {
        // Given
        var first = new Sentinels("aaaaaaaa");
        var second = new Sentinels("bbbbbbbb");

        // When
        var one = first.Next(SentinelKinds.Reference);
        var other = second.Next(SentinelKinds.Reference);

        // Then
        Assert.Equal("kit_reference_aaaaaaaa_1", one);
        Assert.Equal("kit_reference_bbbbbbbb_1", other);
    }

    [Fact]
    public void GivenNoTag_WhenSentinelsAreCreated_ThenEachHasATagOfItsOwn()
    {
        // When
        var first = new Sentinels();
        var second = new Sentinels();

        // Then
        Assert.Matches("^[0-9a-f]{8}$", first.Tag);
        Assert.NotEqual(first.Tag, second.Tag);
        Assert.NotEqual(first.Next(SentinelKinds.Secret), second.Next(SentinelKinds.Secret));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void GivenAnEmptyTag_WhenSentinelsAreCreated_ThenItIsRefused(string tag)
    {
        // When
        var failure = Record.Exception(() => new Sentinels(tag));

        // Then
        Assert.IsType<ArgumentException>(failure);
    }

    [Fact]
    public void GivenAKindThatIsNotDefined_WhenASentinelIsAsked_ThenItIsRefusedAndNothingIsMade()
    {
        // Given
        var sentinels = new Sentinels("abcdef12");

        // When
        var failure = Record.Exception(() => sentinels.Next((SentinelKinds)42));

        // Then
        Assert.IsType<ArgumentOutOfRangeException>(failure);
        Assert.Empty(sentinels.Made);
    }

    [Theory]
    [InlineData("status")]
    [InlineData("event")]
    [InlineData("purchase")]
    [InlineData("plan")]
    [InlineData("coupon")]
    [InlineData("mailbox")]
    public void GivenAValueOfAKindTheRuleDoesNotForbid_WhenTheKitMakesIt_ThenItIsUniqueAndNoSentinel(string kind)
    {
        // Given
        var sentinels = new Sentinels("abcdef12");
        var key = sentinels.Next(SentinelKinds.Key);

        // When: the kit's own values share the numbering of its sentinels
        var value = sentinels.Next(kind);

        // Then
        Assert.Equal($"kit_{kind}_abcdef12_2", value);
        Assert.Equal([new Sentinel(SentinelKinds.Key, key)], sentinels.Made);
    }

    public static TheoryData<string, SentinelKinds> Words => new()
    {
        { "customer", SentinelKinds.CustomerId },
        { "subscription", SentinelKinds.SubscriptionId },
        { "checkout", SentinelKinds.CheckoutId },
        { "reference", SentinelKinds.Reference },
        { "key", SentinelKinds.Key },
        { "secret", SentinelKinds.Secret }
    };

    [Theory]
    [MemberData(nameof(Words))]
    public void GivenAKindsWord_WhenTheKitMakesAValueOfIt_ThenItIsASentinelOfThatKind(string word, SentinelKinds kind)
    {
        // Given
        var sentinels = new Sentinels("abcdef12");

        // When
        var value = sentinels.Next(word);

        // Then
        Assert.Equal([new Sentinel(kind, $"kit_{word}_abcdef12_1")], sentinels.Made);
        Assert.Equal($"kit_{word}_abcdef12_1", value);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void GivenNoKindWord_WhenTheKitAsksForAValue_ThenItIsRefused(string kind)
    {
        // Given
        var sentinels = new Sentinels("abcdef12");

        // When
        var failure = Record.Exception(() => sentinels.Next(kind));

        // Then
        Assert.IsType<ArgumentException>(failure);
    }

    [Fact]
    public async Task GivenSeveralThreads_WhenTheyMakeSentinelsAtOnce_ThenEveryValueIsMadeOnceAndListed()
    {
        // Given
        var sentinels = new Sentinels("abcdef12");

        // When
        var made = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
            Enumerable.Range(0, 250).Select(_ => sentinels.Next(SentinelKinds.Key)).ToList(),
            TestContext.Current.CancellationToken)));

        // Then
        var values = made.SelectMany(batch => batch).ToList();
        Assert.Equal(2000, values.Distinct().Count());
        Assert.Equal(values.Order(), sentinels.Made.Select(sentinel => sentinel.Value).Order());
    }
}
