using ArturRios.Billing.Gateway;

namespace ArturRios.Billing.Testing;

/// <summary>
/// One neutral instruction to a gateway stub, which the stub turns into its company's own answer. The kit programs a
/// gateway stub only with these.
/// </summary>
public sealed record GatewayStubAnswer
{
    private GatewayStubAnswer(GatewayStubAnswerKinds kind, string? code = null,
        GatewayPaymentStates? paymentState = null)
    {
        Kind = kind;
        Code = code;
        PaymentState = paymentState;
    }

    /// <summary>What the stub does.</summary>
    public GatewayStubAnswerKinds Kind { get; }

    /// <summary>The company's code a <see cref="GatewayStubAnswerKinds.Declined"/> carries; null for every other kind.</summary>
    public string? Code { get; }

    /// <summary>
    /// The state of the payment a <see cref="GatewayStubAnswerKinds.Succeeded"/> answer makes: Pending or Succeeded; null
    /// for every other kind.
    /// </summary>
    public GatewayPaymentStates? PaymentState { get; }

    /// <summary>The company does what was asked.</summary>
    /// <param name="paymentState">The state of the payment it makes: Succeeded unless given, or Pending.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="paymentState"/> is neither Pending nor Succeeded.</exception>
    public static GatewayStubAnswer Succeeded(GatewayPaymentStates paymentState = GatewayPaymentStates.Succeeded) =>
        paymentState is GatewayPaymentStates.Pending or GatewayPaymentStates.Succeeded
            ? new GatewayStubAnswer(GatewayStubAnswerKinds.Succeeded, paymentState: paymentState)
            : throw new ArgumentOutOfRangeException(nameof(paymentState), paymentState,
                "A succeeded answer's payment is Pending or Succeeded.");

    /// <summary>The company declines with a code.</summary>
    /// <param name="code">The company's decline code.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="ArgumentException"><paramref name="code"/> is null, empty or white space.</exception>
    public static GatewayStubAnswer Declined(string code)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        return new GatewayStubAnswer(GatewayStubAnswerKinds.Declined, code);
    }

    /// <summary>The company needs the customer to complete a step.</summary>
    /// <returns>The answer.</returns>
    public static GatewayStubAnswer NeedsCustomer() => new(GatewayStubAnswerKinds.NeedsCustomer);

    /// <summary>The company does not know the object the call names.</summary>
    /// <returns>The answer.</returns>
    public static GatewayStubAnswer NotFound() => new(GatewayStubAnswerKinds.NotFound);

    /// <summary>The company answers a server error after receiving the request.</summary>
    /// <returns>The answer.</returns>
    public static GatewayStubAnswer ServerError() => new(GatewayStubAnswerKinds.ServerError);

    /// <summary>The request times out after the company received it.</summary>
    /// <returns>The answer.</returns>
    public static GatewayStubAnswer Timeout() => new(GatewayStubAnswerKinds.Timeout);

    /// <summary>The request fails to connect.</summary>
    /// <returns>The answer.</returns>
    public static GatewayStubAnswer NetworkFailure() => new(GatewayStubAnswerKinds.NetworkFailure);

    /// <summary>The company answers something its documentation does not describe.</summary>
    /// <returns>The answer.</returns>
    public static GatewayStubAnswer Undocumented() => new(GatewayStubAnswerKinds.Undocumented);
}
