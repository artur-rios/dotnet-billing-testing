using ArturRios.Billing.Gateway;

namespace ArturRios.Billing.Testing;

/// <summary>
/// An <see cref="IPaymentGatewayFactory"/> over <see cref="FakePaymentGateway"/>s, for a billing engine that creates
/// one gateway per seller account: the same <c>account</c> credential gives back the same fake, so a test can script
/// the gateway the engine creates.
/// </summary>
/// <param name="company">The company the fakes report; <c>fake</c> unless given.</param>
/// <param name="currencies">The currencies the fakes charge in; BRL and USD unless given.</param>
public sealed class FakePaymentGatewayFactory(string company = "fake", IEnumerable<string>? currencies = null)
    : IPaymentGatewayFactory
{
    /// <summary>The name of the factory's one credential field.</summary>
    public const string AccountField = "account";

    private readonly Lock _gate = new();
    private readonly Dictionary<string, FakePaymentGateway> _gateways = new(StringComparer.Ordinal);
    private readonly string[] _currencies = [.. currencies ?? ["BRL", "USD"]];

    /// <inheritdoc />
    public string Company => company;

    /// <summary>One field, <c>account</c>, which is not a secret.</summary>
    public IReadOnlyList<GatewayCredentialField> CredentialFields { get; } =
        [new(AccountField, "Account", isSecret: false)];

    /// <summary>The fake for the credentials' account, created the first time the account is seen.</summary>
    /// <param name="credentials">The credentials, by field name.</param>
    /// <returns>
    /// Succeeded with the account's fake, or Declined with <see cref="GatewayErrorCodes.CredentialsInvalid"/>, naming
    /// the field, when <c>account</c> is missing or blank.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="credentials"/> is null.</exception>
    public GatewayResult<IPaymentGateway> Create(IReadOnlyDictionary<string, string> credentials)
    {
        ArgumentNullException.ThrowIfNull(credentials);
        if (!credentials.TryGetValue(AccountField, out var account) || string.IsNullOrWhiteSpace(account))
        {
            return GatewayResult<IPaymentGateway>.Declined(GatewayErrorCodes.CredentialsInvalid,
                $"The credential field {AccountField} is missing or empty.");
        }

        lock (_gate)
        {
            if (!_gateways.TryGetValue(account, out var gateway))
            {
                _gateways[account] = gateway = new FakePaymentGateway(company, _currencies);
            }

            return GatewayResult<IPaymentGateway>.Succeeded(gateway);
        }
    }
}
