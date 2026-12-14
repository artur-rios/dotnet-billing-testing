using System.Net;
using ArturRios.Billing.Gateway;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ArturRios.Billing.Testing.Tests.Gateway.Fakes;

/// <summary>A gateway stub for the plug-in tests: answers queued per operation, Succeeded when none is queued.</summary>
public sealed class ProbeGatewayStub : IPaymentGatewayStub
{
    private readonly Lock _gate = new();
    private readonly Dictionary<GatewayOperations, Queue<GatewayStubAnswer>> _answers = [];
    private readonly List<GatewayStubCall> _calls = [];

    public Dictionary<string, string> IssuerCountries { get; } = [];

    public IReadOnlyList<GatewayStubCall> Calls
    {
        get
        {
            lock (_gate)
            {
                return [.. _calls];
            }
        }
    }

    public void Answer(GatewayOperations operation, GatewayStubAnswer answer)
    {
        lock (_gate)
        {
            if (!_answers.TryGetValue(operation, out var queue))
            {
                _answers[operation] = queue = new Queue<GatewayStubAnswer>();
            }

            queue.Enqueue(answer);
        }
    }

    public void SetIssuerCountry(string token, string country) => IssuerCountries[token] = country;

    public string NotificationBody(StubNotification notification) => notification.EventId;

    public GatewayStubAnswer Serve(GatewayStubCall call)
    {
        lock (_gate)
        {
            _calls.Add(call);
            return _answers.TryGetValue(call.Operation, out var queue) && queue.Count > 0
                ? queue.Dequeue()
                : GatewayStubAnswer.Succeeded();
        }
    }
}

/// <summary>A gateway that only checks credentials, against its stub; when given an API client, it calls it first.</summary>
public sealed class ProbeGateway(
    string company,
    ProbeGatewayStub stub,
    ILogger<ProbeGateway> logger,
    HttpClient? api = null) : IPaymentGateway
{
    public string Company => company;

    public IReadOnlySet<string> Currencies { get; } = new HashSet<string> { "BRL" };

    public async Task<GatewayResult<bool>> CheckCredentialsAsync(CancellationToken cancellationToken)
    {
        if (api is not null)
        {
            try
            {
                using var response = await api.GetAsync(new Uri("https://api.company.invalid/v1/account"),
                    cancellationToken);
                if (response.StatusCode != HttpStatusCode.OK)
                {
                    return GatewayResult<bool>.Unavailable(outcomeUnknown: false);
                }
            }
            catch (HttpRequestException)
            {
                return GatewayResult<bool>.Unavailable(outcomeUnknown: false);
            }
        }

        logger.LogDebug("Checking credentials");
        var answer = stub.Serve(new GatewayStubCall(GatewayOperations.CheckCredentials));
        return answer.Kind switch
        {
            GatewayStubAnswerKinds.Succeeded => GatewayResult<bool>.Succeeded(true),
            GatewayStubAnswerKinds.Declined => GatewayResult<bool>.Declined(answer.Code!),
            _ => GatewayResult<bool>.Unavailable(outcomeUnknown: false)
        };
    }

    public Task<GatewayResult<GatewayPayment>> ChargeSavedMethodAsync(SavedMethodCharge request,
        CancellationToken cancellationToken) => Task.FromResult(GatewayResult<GatewayPayment>.Unavailable());

    public Task<GatewayResult<GatewayRefund>> RefundAsync(RefundRequest request, CancellationToken cancellationToken) =>
        Task.FromResult(GatewayResult<GatewayRefund>.Unavailable());

    public Task<GatewayResult<GatewayPayment>> GetPaymentAsync(string paymentId,
        CancellationToken cancellationToken) => Task.FromResult(GatewayResult<GatewayPayment>.Unavailable());

    public Task<GatewayResult<GatewayPayment?>> FindPaymentAsync(string reference,
        CancellationToken cancellationToken) => Task.FromResult(GatewayResult<GatewayPayment?>.Unavailable());

    public Task<GatewayResult<SavedMethod>> GetSavedMethodAsync(string methodToken,
        CancellationToken cancellationToken) => Task.FromResult(GatewayResult<SavedMethod>.Unavailable());

    public Task<GatewayResult<bool>> RemoveSavedMethodAsync(string methodToken,
        CancellationToken cancellationToken) => Task.FromResult(GatewayResult<bool>.Unavailable());

    public Task<NotificationResult> ReadNotificationAsync(GatewayNotification notification, DateTimeOffset now,
        CancellationToken cancellationToken) => Task.FromResult(NotificationResult.Refused);
}

/// <summary>The conforming probe fixture: registers <see cref="ProbeGateway"/> from an API key under the prefix.</summary>
public class ProbeGatewayFixture : IPaymentGatewayFixture
{
    public ProbeGatewayStub ProbeStub { get; } = new();

    public string NotificationSecret { get; } = $"whsec_{Guid.NewGuid():N}";

    public IPaymentGatewayStub Stub => ProbeStub;

    public IWebhookSigner Signer => new Testing.Tests.Fakes.FakeSigner(NotificationSecret);

    public IReadOnlyDictionary<string, string> Credentials { get; } =
        new Dictionary<string, string> { ["api_key"] = $"sk_probe_{Guid.NewGuid():N}" };

    public virtual GatewayCapabilities Capabilities => new()
    {
        Company = "probe",
        Currencies = new HashSet<string> { "BRL" },
        MethodInterfaces = new HashSet<GatewayMethodInterfaces> { GatewayMethodInterfaces.Card },
        PassesIdempotencyKeys = true,
        NotificationTolerance = TimeSpan.FromMinutes(5),
        NotificationKinds = [new("payment.succeeded", GatewayEventTypes.PaymentSucceeded)],
        UnmappedKind = "account.updated"
    };

    public virtual IReadOnlyDictionary<string, string> Settings(string prefix) =>
        new Dictionary<string, string> { [$"{prefix}_API_KEY"] = Credentials["api_key"] };

    public virtual void Register(IServiceCollection services, Func<string, string?> read, string prefix)
    {
        new PrefixedSettings(read, prefix).Required("API_KEY");
        services.AddSingleton<IPaymentGateway>(provider => new ProbeGateway("probe", ProbeStub,
            provider.GetRequiredService<ILogger<ProbeGateway>>(), ApiClient(provider)));
    }

    protected virtual HttpClient? ApiClient(IServiceProvider provider) => null;
}

public sealed class NoCurrencyGatewayFixture : ProbeGatewayFixture
{
    public override GatewayCapabilities Capabilities =>
        base.Capabilities with { Currencies = new HashSet<string>() };
}

public sealed class NoInterfaceGatewayFixture : ProbeGatewayFixture
{
    public override GatewayCapabilities Capabilities =>
        base.Capabilities with { MethodInterfaces = new HashSet<GatewayMethodInterfaces>() };
}

public sealed class KindTwiceGatewayFixture : ProbeGatewayFixture
{
    public override GatewayCapabilities Capabilities => base.Capabilities with
    {
        NotificationKinds =
        [
            new("payment.succeeded", GatewayEventTypes.PaymentSucceeded),
            new("payment.succeeded", GatewayEventTypes.PaymentFailed)
        ]
    };
}

public sealed class ZeroToleranceGatewayFixture : ProbeGatewayFixture
{
    public override GatewayCapabilities Capabilities =>
        base.Capabilities with { NotificationTolerance = TimeSpan.Zero };
}

public sealed class NoDeclarationGatewayFixture : ProbeGatewayFixture
{
    public override GatewayCapabilities Capabilities => null!;
}

/// <summary>Its gateway calls the company over a client that does not go through the stub (AF-02).</summary>
public sealed class BypassingGatewayFixture : ProbeGatewayFixture
{
    public override void Register(IServiceCollection services, Func<string, string?> read, string prefix)
    {
        services.AddHttpClient("company");
        base.Register(services, read, prefix);
    }

    protected override HttpClient ApiClient(IServiceProvider provider) =>
        provider.GetRequiredService<IHttpClientFactory>().CreateClient("company");
}

public sealed class RegistersNoGatewayFixture : ProbeGatewayFixture
{
    public override void Register(IServiceCollection services, Func<string, string?> read, string prefix)
    {
    }
}

public sealed class MissingKeyGatewayFixture : ProbeGatewayFixture
{
    public override IReadOnlyDictionary<string, string> Settings(string prefix) => null!;
}
