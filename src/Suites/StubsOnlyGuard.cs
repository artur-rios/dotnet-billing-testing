using System.Collections.Concurrent;

namespace ArturRios.Billing.Testing;

/// <summary>
/// The primary handler of every <see cref="IHttpClientFactory"/> client the fixture does not route to its stub: it
/// records the request and fails it, so the request never leaves the machine and the check fails on the stubs-only rule.
/// </summary>
internal sealed class StubsOnlyGuard(ConcurrentQueue<string> bypasses) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var target = $"{request.Method} {request.RequestUri?.GetLeftPart(UriPartial.Path)}";
        bypasses.Enqueue(target);
        return Task.FromException<HttpResponseMessage>(new HttpRequestException(
            $"{KitRules.StubsOnly}: the kit refused {target}, which does not go through the fixture's stub."));
    }
}
