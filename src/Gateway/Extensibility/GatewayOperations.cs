using ArturRios.Billing.Gateway;

namespace ArturRios.Billing.Testing;

/// <summary>The gateway operations the kit programs a gateway stub for, and the stub records calls of.</summary>
public enum GatewayOperations
{
    /// <summary><see cref="IPaymentGateway.CheckCredentialsAsync"/>.</summary>
    CheckCredentials,

    /// <summary><see cref="ICardGateway.PrepareCardEntryAsync"/>.</summary>
    PrepareCardEntry,

    /// <summary><see cref="ICardGateway.ConfirmCardAsync"/>.</summary>
    ConfirmCard,

    /// <summary><see cref="ICardGateway.GetCardConfirmationAsync"/>.</summary>
    GetCardConfirmation,

    /// <summary><see cref="IPaymentGateway.ChargeSavedMethodAsync"/>.</summary>
    ChargeSavedMethod,

    /// <summary><see cref="IPixGateway.StartPixPaymentAsync"/>.</summary>
    StartPixPayment,

    /// <summary><see cref="IPaymentGateway.RefundAsync"/>.</summary>
    Refund,

    /// <summary><see cref="IPaymentGateway.GetPaymentAsync"/>.</summary>
    GetPayment,

    /// <summary><see cref="IPaymentGateway.FindPaymentAsync"/>.</summary>
    FindPayment,

    /// <summary><see cref="IPaymentGateway.GetSavedMethodAsync"/>.</summary>
    GetSavedMethod,

    /// <summary><see cref="IPaymentGateway.RemoveSavedMethodAsync"/>.</summary>
    RemoveSavedMethod,

    /// <summary>
    /// <see cref="IPaymentGateway.ReadNotificationAsync"/>, which reaches the company only for a gateway that verifies a
    /// notification by reading its object back.
    /// </summary>
    ReadNotification
}
