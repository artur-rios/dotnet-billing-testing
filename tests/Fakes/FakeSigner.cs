using System.Security.Cryptography;
using System.Text;

namespace ArturRios.Billing.Testing.Tests.Fakes;

/// <summary>Signs a body the fake provider's way: an HMAC-SHA256 of the Unix time, a dot and the body.</summary>
public sealed class FakeSigner(string secret) : IWebhookSigner
{
    public string SignatureHeaderName => "Fake-Signature";

    public IReadOnlyDictionary<string, string> Sign(string body, DateTimeOffset at)
    {
        var timestamp = at.ToUnixTimeSeconds();
        var signature = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret),
            Encoding.UTF8.GetBytes($"{timestamp}.{body}"));
        return new Dictionary<string, string>
        {
            [SignatureHeaderName] = $"t={timestamp},v1={Convert.ToHexStringLower(signature)}"
        };
    }
}
