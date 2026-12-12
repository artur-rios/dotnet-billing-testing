namespace ArturRios.Billing.Testing;

/// <summary>
/// The <see cref="IBillingProvider"/> operations that reach the provider's API, which the kit programs the stub for and
/// the stub records calls of. Reading a webhook is not one: it never calls the provider.
/// </summary>
public enum ProviderOperations
{
    /// <summary><see cref="IBillingProvider.CreateCheckoutAsync"/>.</summary>
    CreateCheckout,

    /// <summary><see cref="IBillingProvider.GetCheckoutStateAsync"/>.</summary>
    GetCheckoutState,

    /// <summary><see cref="IBillingProvider.CancelCheckoutAsync"/>.</summary>
    CancelCheckout,

    /// <summary><see cref="IBillingProvider.ChangePlanAsync"/>.</summary>
    ChangePlan,

    /// <summary><see cref="IBillingProvider.ChangeQuantityAsync"/>.</summary>
    ChangeQuantity,

    /// <summary><see cref="IBillingProvider.CancelSubscriptionAsync"/>.</summary>
    CancelSubscription,

    /// <summary><see cref="IBillingProvider.GetSubscriptionStateAsync"/>.</summary>
    GetSubscriptionState,

    /// <summary><see cref="IBillingProvider.CreatePortalSessionAsync"/>.</summary>
    CreatePortalSession,

    /// <summary><see cref="IBillingProvider.GetPricesAsync"/>.</summary>
    GetPrices
}
