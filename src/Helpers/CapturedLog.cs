using Microsoft.Extensions.Logging;

namespace ArturRios.Billing.Testing;

/// <summary>One log line <see cref="LogCapture"/> recorded.</summary>
/// <param name="Category">The logger's category name.</param>
/// <param name="Level">The line's level.</param>
/// <param name="EventId">The line's event id.</param>
/// <param name="Message">The line as its formatter wrote it.</param>
/// <param name="Arguments">
/// The line's structured values, as the logger received them: for a message template, each named value and the
/// template itself under <c>{OriginalFormat}</c>. Empty when the state carried none.
/// </param>
/// <param name="Scopes">The scopes open when the line was written, outermost first.</param>
/// <param name="Exception">The exception logged with the line, if any.</param>
public sealed record CapturedLog(
    string Category,
    LogLevel Level,
    EventId EventId,
    string Message,
    IReadOnlyList<KeyValuePair<string, object?>> Arguments,
    IReadOnlyList<object?> Scopes,
    Exception? Exception);
