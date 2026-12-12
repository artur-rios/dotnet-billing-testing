using ArturRios.Billing.Gateway;

namespace ArturRios.Billing.Testing;

/// <summary>The payment-method interfaces of the gateway contract a gateway package may implement.</summary>
public enum GatewayMethodInterfaces
{
    /// <summary><see cref="ICardGateway"/>.</summary>
    Card,

    /// <summary><see cref="IPixGateway"/>.</summary>
    Pix
}

/// <summary>Maps a <see cref="GatewayMethodInterfaces"/> value to its contract interface.</summary>
public static class GatewayMethodInterfacesExtensions
{
    /// <summary>The contract interface a value names.</summary>
    /// <param name="methodInterface">The method interface.</param>
    /// <returns><see cref="ICardGateway"/> or <see cref="IPixGateway"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="methodInterface"/> is not a defined value.</exception>
    public static Type InterfaceType(this GatewayMethodInterfaces methodInterface) => methodInterface switch
    {
        GatewayMethodInterfaces.Card => typeof(ICardGateway),
        GatewayMethodInterfaces.Pix => typeof(IPixGateway),
        _ => throw new ArgumentOutOfRangeException(nameof(methodInterface), methodInterface, null)
    };
}
