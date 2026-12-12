using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ArturRios.Billing.Testing;

/// <summary>
/// An <see cref="HttpMessageHandler"/> that answers requests from queued answers, matched by method and path, and
/// records every request it receives. A provider's stub can be built on it by plugging it into the provider's
/// <see cref="HttpClient"/>.
/// </summary>
/// <remarks>
/// <para>
/// Each queued answer serves one request: answers queued on the same method and path are served in the order they were
/// queued. A path matches the request's path exactly, ignoring its query. A request no queued answer matches is
/// answered with a server error and recorded as unmatched, so the provider sees an unexpected failure rather than a
/// hang.
/// </para>
/// <para>The handler never opens a connection, and is safe to use from several threads.</para>
/// </remarks>
public sealed class ProgrammableHttpHandler : HttpMessageHandler
{
    private const string DefaultMediaType = "application/json";

    private readonly Lock _gate = new();
    private readonly List<QueuedAnswer> _answers = [];
    private readonly List<RecordedRequest> _requests = [];

    /// <summary>Every request received so far, in the order it arrived.</summary>
    public IReadOnlyList<RecordedRequest> Requests
    {
        get
        {
            lock (_gate)
            {
                return [.. _requests];
            }
        }
    }

    /// <summary>The requests no queued answer matched, in the order they arrived.</summary>
    public IReadOnlyList<RecordedRequest> UnmatchedRequests
    {
        get
        {
            lock (_gate)
            {
                return [.. _requests.Where(request => !request.Matched)];
            }
        }
    }

    /// <summary>Queues a response for the next request with this method and path.</summary>
    /// <param name="method">The request method to match.</param>
    /// <param name="path">The request path to match, starting with <c>/</c> and without a query.</param>
    /// <param name="status">The response's status.</param>
    /// <param name="body">The response's body; none when null.</param>
    /// <param name="mediaType">The body's media type; <c>application/json</c> unless given.</param>
    /// <exception cref="ArgumentNullException"><paramref name="method"/> or <paramref name="mediaType"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="path"/> is null, does not start with <c>/</c>, or carries a query.
    /// </exception>
    public void Answer(HttpMethod method, string path, HttpStatusCode status, string? body = null,
        string mediaType = DefaultMediaType)
    {
        ArgumentNullException.ThrowIfNull(mediaType);
        Queue(method, path, request => Task.FromResult(Respond(request, status, body, mediaType)));
    }

    /// <summary>
    /// Queues a timeout for the next request with this method and path: the request throws what
    /// <see cref="HttpClient"/> throws when its own timeout elapses, a <see cref="TaskCanceledException"/> whose inner
    /// exception is a <see cref="TimeoutException"/>.
    /// </summary>
    /// <param name="method">The request method to match.</param>
    /// <param name="path">The request path to match, starting with <c>/</c> and without a query.</param>
    /// <exception cref="ArgumentNullException"><paramref name="method"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="path"/> is null, does not start with <c>/</c>, or carries a query.
    /// </exception>
    public void AnswerTimeout(HttpMethod method, string path) =>
        Queue(method, path, _ => Task.FromException<HttpResponseMessage>(new TaskCanceledException(
            "The request was canceled due to the configured HttpClient.Timeout of 100 seconds elapsing.",
            new TimeoutException("The operation was canceled."))));

    /// <summary>
    /// Queues a network failure for the next request with this method and path: the request throws what
    /// <see cref="HttpClient"/> throws when the connection is refused, an <see cref="HttpRequestException"/> of
    /// <see cref="HttpRequestError.ConnectionError"/> whose inner exception is a <see cref="SocketException"/>.
    /// </summary>
    /// <param name="method">The request method to match.</param>
    /// <param name="path">The request path to match, starting with <c>/</c> and without a query.</param>
    /// <exception cref="ArgumentNullException"><paramref name="method"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="path"/> is null, does not start with <c>/</c>, or carries a query.
    /// </exception>
    public void AnswerNetworkFailure(HttpMethod method, string path) =>
        Queue(method, path, _ => Task.FromException<HttpResponseMessage>(new HttpRequestException(
            HttpRequestError.ConnectionError, "Connection refused",
            new SocketException((int)SocketError.ConnectionRefused))));

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var uri = request.RequestUri;
        var path = uri is { IsAbsoluteUri: true } ? uri.AbsolutePath : uri?.OriginalString ?? "";
        var query = uri is { IsAbsoluteUri: true } ? uri.Query : "";
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);

        QueuedAnswer? answer;
        lock (_gate)
        {
            answer = _answers.FirstOrDefault(queued => queued.Method == request.Method && queued.Path == path);
            if (answer is not null)
            {
                _answers.Remove(answer);
            }

            _requests.Add(new RecordedRequest(request.Method, path, query, HeadersOf(request), body,
                answer is not null));
        }

        return answer is null
            ? Respond(request, HttpStatusCode.InternalServerError,
                $"No answer is queued for {request.Method} {path}.", "text/plain")
            : await answer.Serve(request);
    }

    private void Queue(HttpMethod method, string path, Func<HttpRequestMessage, Task<HttpResponseMessage>> serve)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (path is null || !path.StartsWith('/') || path.Contains('?'))
        {
            throw new ArgumentException("The path must start with '/' and carry no query.", nameof(path));
        }

        lock (_gate)
        {
            _answers.Add(new QueuedAnswer(method, path, serve));
        }
    }

    private static HttpResponseMessage Respond(HttpRequestMessage request, HttpStatusCode status, string? body,
        string mediaType) =>
        new(status)
        {
            RequestMessage = request,
            Content = body is null ? new ByteArrayContent([]) : new StringContent(body, Encoding.UTF8, mediaType)
        };

    private static Dictionary<string, string> HeadersOf(HttpRequestMessage request)
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var all = request.Content is null ? request.Headers : request.Headers.Concat(request.Content.Headers);
        foreach (var (name, values) in all)
        {
            headers[name] = string.Join(", ", values);
        }

        return headers;
    }

    private sealed record QueuedAnswer(
        HttpMethod Method,
        string Path,
        Func<HttpRequestMessage, Task<HttpResponseMessage>> Serve);
}
