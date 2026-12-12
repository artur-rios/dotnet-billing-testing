namespace ArturRios.Billing.Testing;

/// <summary>One request <see cref="ProgrammableHttpHandler"/> received.</summary>
/// <param name="Method">The request's method.</param>
/// <param name="Path">
/// The request's path, as it appears in its URI, without the query; a request sent with a relative URI, which no
/// answer matches, keeps that URI as it was given.
/// </param>
/// <param name="Query">The request's query, with its leading <c>?</c>; empty when it has none.</param>
/// <param name="Headers">
/// The request's headers and its content's headers, matched in any case; a header with several values holds them
/// joined with <c>", "</c>.
/// </param>
/// <param name="Body">The request's body as text, or null when it had none.</param>
/// <param name="Matched">Whether a queued answer served it; false when it was answered with a server error.</param>
public sealed record RecordedRequest(
    HttpMethod Method,
    string Path,
    string Query,
    IReadOnlyDictionary<string, string> Headers,
    string? Body,
    bool Matched);
