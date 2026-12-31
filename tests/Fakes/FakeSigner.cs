using System.Security.Cryptography;
using System.Text;

namespace ArturRios.Billing.Testing.Tests.Fakes;

/// <summary>Signs a body the fake provider's way: an HMAC-SHA256 of the Unix time, a dot and the body.</summary>
public sealed class FakeSigner(string secret) : IWebhookSigner
{
    public const string HeaderName = "Fake-Signature";

    public string SignatureHeaderName => HeaderName;

    public IReadOnlyDictionary<string, string> Sign(string body, DateTimeOffset at)
    {
        var timestamp = at.ToUnixTimeSeconds();
        return new Dictionary<string, string>
        {
            [HeaderName] = $"t={timestamp},v1={Convert.ToHexStringLower(Signature(secret, timestamp, body))}"
        };
    }

    /// <summary>The signature of a body sent at a Unix time, under a secret.</summary>
    public static byte[] Signature(string secret, long timestamp, string body) =>
        HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{timestamp}.{body}"));
}
