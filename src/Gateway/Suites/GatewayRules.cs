namespace ArturRios.Billing.Testing;

/// <summary>The <c>ArturRios.Billing</c> business rules the gateway checks enforce, as their failures name them.</summary>
internal static class GatewayRules
{
    public const string Result = "Core BR-30 (gateway result)";

    public const string Declined = "Core BR-31 (declined)";

    public const string Unavailable = "Core BR-32 (unavailable)";

    public const string CustomerStep = "Core BR-33 (customer step)";

    public const string IdempotencyKey = "Core BR-34 (idempotency key)";

    public const string CardData = "Core BR-35 (card data)";

    public const string Amount = "Core BR-36 (gateway amounts)";

    public const string BrazilianCard = "Core BR-37 (cards issued in Brazil)";

    public const string Pix = "Core BR-38 (Pix)";

    public const string Notification = "Core BR-39 (notification verification)";

    public const string EventId = "Core BR-40 (event id)";

    public const string MethodInterfaces = "Core BR-41 (method interfaces)";

    public const string Currencies = "Core BR-43 (gateway currencies)";

    public const string Settings = "Core BR-44 (gateway settings)";

    public const string Factory = "Core BR-45 (gateway factory)";

    public const string EventObject = "Core BR-46 (event object)";
}
