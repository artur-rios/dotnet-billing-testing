namespace ArturRios.Billing.Testing;

/// <summary>Signs a webhook body the way the provider does, at the time the kit gives.</summary>
public interface IWebhookSigner
{
    /// <summary>The name of the header that carries the provider's signature.</summary>
    string SignatureHeaderName { get; }

    /// <summary>Signs a body as if the provider sent it at a given time.</summary>
    /// <param name="body">The webhook's raw body.</param>
    /// <param name="at">The time to sign at: the kit's, never the system clock's.</param>
    /// <returns>The headers that carry the signature, as the provider sends them.</returns>
    IReadOnlyDictionary<string, string> Sign(string body, DateTimeOffset at);
}
