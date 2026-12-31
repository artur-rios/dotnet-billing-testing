namespace ArturRios.Billing.Testing;

/// <summary>
/// One neutral instruction to a provider's stub, which the stub turns into its API's own answer. The kit programs a
/// stub only with these, never with a provider's wire format.
/// </summary>
public sealed record StubAnswer
{
    private StubAnswer(StubAnswerKinds kind, string? errorCode = null, string? rawStatus = null)
    {
        Kind = kind;
        ErrorCode = errorCode;
        RawStatus = rawStatus;
    }

    /// <summary>What the stub does.</summary>
    public StubAnswerKinds Kind { get; }

    /// <summary>The provider error code a <see cref="StubAnswerKinds.ClientError"/> returns; null for every other kind.</summary>
    public string? ErrorCode { get; }

    /// <summary>The provider status a <see cref="StubAnswerKinds.Status"/> reports; null for every other kind.</summary>
    public string? RawStatus { get; }

    /// <summary>The expiry the stub reports for a checkout, if any.</summary>
    public DateTimeOffset? ExpiresAt { get; init; }

    /// <summary>A scheduled cancellation the stub reports for a subscription, if any.</summary>
    public DateTimeOffset? CancelsAt { get; init; }

    /// <summary>Answer success.</summary>
    /// <returns>The answer.</returns>
    public static StubAnswer Ok() => new(StubAnswerKinds.Ok);

    /// <summary>Answer a 4xx-class error with a provider error code.</summary>
    /// <remarks>
    /// The stub answers the status and body its provider uses to refuse a request, so that the package reads the code:
    /// never a 4xx the package treats as a passing failure, such as a 429 it answers Unavailable.
    /// </remarks>
    /// <param name="errorCode">The provider's error code.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="ArgumentException"><paramref name="errorCode"/> is null, empty or white space.</exception>
    public static StubAnswer ClientError(string errorCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
        return new StubAnswer(StubAnswerKinds.ClientError, errorCode: errorCode);
    }

    /// <summary>Answer a 5xx-class error.</summary>
    /// <returns>The answer.</returns>
    public static StubAnswer ServerError() => new(StubAnswerKinds.ServerError);

    /// <summary>Let the request time out.</summary>
    /// <returns>The answer.</returns>
    public static StubAnswer Timeout() => new(StubAnswerKinds.Timeout);

    /// <summary>Fail the request's connection.</summary>
    /// <returns>The answer.</returns>
    public static StubAnswer NetworkFailure() => new(StubAnswerKinds.NetworkFailure);

    /// <summary>Answer success with something other than what was asked.</summary>
    /// <returns>The answer.</returns>
    public static StubAnswer NotWhatWasAsked() => new(StubAnswerKinds.NotWhatWasAsked);

    /// <summary>Answer success, reporting a provider status and, optionally, an expiry or a scheduled cancellation.</summary>
    /// <remarks>
    /// The status is the one of the checkout, or of the subscription, the operation's next call names, which the stub
    /// reports exactly as given, documented by its provider or not: the kit also reports a status of its own making,
    /// to see it answered Unavailable.
    /// </remarks>
    /// <param name="rawStatus">The provider status to report, as the provider writes it.</param>
    /// <param name="expiresAt">The expiry to report for a checkout.</param>
    /// <param name="cancelsAt">The scheduled cancellation to report for a subscription.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="ArgumentException"><paramref name="rawStatus"/> is null, empty or white space.</exception>
    public static StubAnswer Status(string rawStatus, DateTimeOffset? expiresAt = null,
        DateTimeOffset? cancelsAt = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawStatus);
        return new StubAnswer(StubAnswerKinds.Status, rawStatus: rawStatus)
        {
            ExpiresAt = expiresAt,
            CancelsAt = cancelsAt
        };
    }
}
