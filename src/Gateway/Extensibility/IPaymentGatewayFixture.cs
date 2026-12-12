using ArturRios.Billing.Gateway;
using Microsoft.Extensions.DependencyInjection;

namespace ArturRios.Billing.Testing;

/// <summary>
/// What a gateway package supplies to be checked: how to register its gateway under test, its settings, the
/// credentials its factory takes, its notification secret, its stub, its signer and its capability declaration. The kit
/// creates a fresh fixture, with its parameterless constructor, for every check.
/// </summary>
public interface IPaymentGatewayFixture
{
    /// <summary>The credentials the package's <see cref="IPaymentGatewayFactory"/> creates a gateway from, by field name.</summary>
    IReadOnlyDictionary<string, string> Credentials { get; }

    /// <summary>The notification secret the settings carry, which <see cref="Signer"/> signs with.</summary>
    string NotificationSecret { get; }

    /// <summary>The company's stub, which every request of the gateway under test must reach.</summary>
    IPaymentGatewayStub Stub { get; }

    /// <summary>Signs notification bodies the way the company does.</summary>
    IWebhookSigner Signer { get; }

    /// <summary>The package's capability declaration, which the kit validates before every check.</summary>
    GatewayCapabilities Capabilities { get; }

    /// <summary>
    /// Registers the gateway under test, as an <see cref="IPaymentGateway"/>, and the package's
    /// <see cref="IPaymentGatewayFactory"/>, reading its settings under <paramref name="prefix"/> and routing every
    /// request they make to <see cref="Stub"/>. The kit may call it more than once on one fixture, each time into a
    /// fresh service collection.
    /// </summary>
    /// <param name="services">The service collection to register into.</param>
    /// <param name="read">Reads a setting by its full name; null when it is not set.</param>
    /// <param name="prefix">The kit prefix to read the settings under.</param>
    void Register(IServiceCollection services, Func<string, string?> read, string prefix);

    /// <summary>The settings the gateway needs under <paramref name="prefix"/>, with sentinel keys and secrets.</summary>
    /// <param name="prefix">The kit prefix to put the settings under.</param>
    /// <returns>The settings, by full name.</returns>
    IReadOnlyDictionary<string, string> Settings(string prefix);
}
