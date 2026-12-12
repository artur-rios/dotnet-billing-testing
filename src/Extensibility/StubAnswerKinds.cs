namespace ArturRios.Billing.Testing;

/// <summary>What a stub does on the next call of the operation a <see cref="StubAnswer"/> was given for.</summary>
public enum StubAnswerKinds
{
    /// <summary>Answers success, with a value the operation would return.</summary>
    Ok,

    /// <summary>Answers a 4xx-class error carrying <see cref="StubAnswer.ErrorCode"/>.</summary>
    ClientError,

    /// <summary>Answers a 5xx-class error.</summary>
    ServerError,

    /// <summary>Does not answer in time: the provider's request times out.</summary>
    Timeout,

    /// <summary>Fails to connect: the provider's request meets a network failure.</summary>
    NetworkFailure,

    /// <summary>Answers success with something other than what was asked, such as a body the provider cannot read.</summary>
    NotWhatWasAsked,

    /// <summary>Answers success, reporting <see cref="StubAnswer.RawStatus"/> as the object's status.</summary>
    Status
}
