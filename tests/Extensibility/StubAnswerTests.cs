namespace ArturRios.Billing.Testing.Tests.Extensibility;

[Trait("Category", "Unit")]
public class StubAnswerTests
{
    public static TheoryData<StubAnswer, StubAnswerKinds> PlainAnswers => new()
    {
        { StubAnswer.Ok(), StubAnswerKinds.Ok },
        { StubAnswer.ServerError(), StubAnswerKinds.ServerError },
        { StubAnswer.Timeout(), StubAnswerKinds.Timeout },
        { StubAnswer.NetworkFailure(), StubAnswerKinds.NetworkFailure },
        { StubAnswer.NotWhatWasAsked(), StubAnswerKinds.NotWhatWasAsked }
    };

    [Theory]
    [MemberData(nameof(PlainAnswers))]
    public void GivenAPlainAnswer_WhenItIsBuilt_ThenItHasItsKindAndNothingElse(StubAnswer answer, StubAnswerKinds kind)
    {
        // Then
        Assert.Equal(kind, answer.Kind);
        Assert.Null(answer.ErrorCode);
        Assert.Null(answer.RawStatus);
        Assert.Null(answer.ExpiresAt);
        Assert.Null(answer.CancelsAt);
    }

    [Fact]
    public void GivenAnErrorCode_WhenAClientErrorIsBuilt_ThenItCarriesTheCode()
    {
        // When
        var answer = StubAnswer.ClientError("resource_missing");

        // Then
        Assert.Equal(StubAnswerKinds.ClientError, answer.Kind);
        Assert.Equal("resource_missing", answer.ErrorCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void GivenNoErrorCode_WhenAClientErrorIsBuilt_ThenItThrows(string? code)
    {
        // When / Then
        Assert.ThrowsAny<ArgumentException>(() => StubAnswer.ClientError(code!));
    }

    [Fact]
    public void GivenARawStatusAndTimes_WhenAStatusAnswerIsBuilt_ThenItCarriesThem()
    {
        // Given
        var expires = new DateTimeOffset(2026, 12, 13, 0, 0, 0, TimeSpan.Zero);
        var cancels = expires.AddDays(30);

        // When
        var answer = StubAnswer.Status("open", expires, cancels);

        // Then
        Assert.Equal(StubAnswerKinds.Status, answer.Kind);
        Assert.Equal("open", answer.RawStatus);
        Assert.Equal(expires, answer.ExpiresAt);
        Assert.Equal(cancels, answer.CancelsAt);
        Assert.Null(answer.ErrorCode);
    }

    [Fact]
    public void GivenOnlyARawStatus_WhenAStatusAnswerIsBuilt_ThenItReportsNoTimes()
    {
        // When
        var answer = StubAnswer.Status("active");

        // Then
        Assert.Null(answer.ExpiresAt);
        Assert.Null(answer.CancelsAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void GivenNoRawStatus_WhenAStatusAnswerIsBuilt_ThenItThrows(string? status)
    {
        // When / Then
        Assert.ThrowsAny<ArgumentException>(() => StubAnswer.Status(status!));
    }

    [Fact]
    public void GivenAnOkAnswer_WhenAnExpiryIsAdded_ThenItKeepsItsKindAndCarriesTheExpiry()
    {
        // Given
        var expires = new DateTimeOffset(2026, 12, 13, 0, 0, 0, TimeSpan.Zero);

        // When
        var answer = StubAnswer.Ok() with { ExpiresAt = expires };

        // Then
        Assert.Equal(StubAnswerKinds.Ok, answer.Kind);
        Assert.Equal(expires, answer.ExpiresAt);
    }
}
