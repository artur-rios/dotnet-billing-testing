namespace ArturRios.Billing.Testing;

/// <summary>What a gateway stub does on the next call of the operation a <see cref="GatewayStubAnswer"/> was given for.</summary>
public enum GatewayStubAnswerKinds
{
    /// <summary>The company does what was asked; a payment it makes is <see cref="GatewayStubAnswer.PaymentState"/>.</summary>
    Succeeded,

    /// <summary>The company declines, with <see cref="GatewayStubAnswer.Code"/>.</summary>
    Declined,

    /// <summary>The company needs the customer to complete a step, such as 3-D Secure.</summary>
    NeedsCustomer,

    /// <summary>The company does not know the object the call names.</summary>
    NotFound,

    /// <summary>The company answers a server error, after receiving the request.</summary>
    ServerError,

    /// <summary>The request times out, after the company received it.</summary>
    Timeout,

    /// <summary>The request fails to connect: the company never receives it.</summary>
    NetworkFailure,

    /// <summary>The company answers something its documentation does not describe.</summary>
    Undocumented
}
