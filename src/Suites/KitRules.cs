namespace ArturRios.Billing.Testing;

/// <summary>The kit's own rules, as a failure names them.</summary>
internal static class KitRules
{
    public const string CapabilityDeclaration = "Kit BR-06 (capability declaration)";

    public const string Signer = "Kit FR-PL-04 (webhook signer)";

    public const string Catalog = "Kit FR-PL-08 (conformance catalog)";

    public const string Registration = "Kit FR-PL-02 (fixture registration)";

    public const string PortalSession = "Kit FR-PP-01 (portal session)";

    public const string NoCallAtRegistration = "Kit FR-ST-04 (no call at registration)";

    public const string Logging = "Kit BR-16 (the contract's logging prohibition)";

    public const string StubsOnly = "Kit BR-20 (stubs only)";

    public const string GatewayDeclaration = "Kit BR-24 (gateway capability declaration)";

    public const string GatewayRegistration = "Kit FR-GP-02 (gateway fixture registration)";
}
