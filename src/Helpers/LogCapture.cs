using Microsoft.Extensions.Logging;

namespace ArturRios.Billing.Testing;

/// <summary>
/// An <see cref="ILoggerProvider"/> that records every log line written through it, at every level, with its
/// arguments, its open scopes and its exception, so a test can read what a provider logged.
/// </summary>
/// <remarks>
/// Install it with <c>LoggingBuilderExtensions.AddProvider</c>, and set the minimum level to
/// <see cref="LogLevel.Trace"/> so the logging pipeline lets every line through. Loggers it creates are safe to write
/// from several threads; scopes follow the asynchronous flow that opened them.
/// </remarks>
public sealed class LogCapture : ILoggerProvider
{
    private readonly Lock _gate = new();
    private readonly List<CapturedLog> _lines = [];
    private readonly AsyncLocal<ScopeNode?> _scopes = new();

    /// <summary>Every line recorded so far, in the order it was written.</summary>
    public IReadOnlyList<CapturedLog> Lines
    {
        get
        {
            lock (_gate)
            {
                return [.. _lines];
            }
        }
    }

    /// <summary>Creates a logger that records into this capture.</summary>
    /// <param name="categoryName">The logger's category name.</param>
    /// <returns>The logger.</returns>
    public ILogger CreateLogger(string categoryName) => new CapturingLogger(this, categoryName);

    /// <summary>Does nothing: the recorded lines stay readable after the logging pipeline is disposed.</summary>
    public void Dispose()
    {
    }

    private void Record(CapturedLog line)
    {
        lock (_gate)
        {
            _lines.Add(line);
        }
    }

    private IReadOnlyList<object?> OpenScopes()
    {
        var scopes = new List<object?>();
        for (var node = _scopes.Value; node is not null; node = node.Parent)
        {
            scopes.Add(node.State);
        }

        scopes.Reverse();
        return scopes;
    }

    private sealed record ScopeNode(object? State, ScopeNode? Parent);

    private sealed class Scope(LogCapture capture, ScopeNode node) : IDisposable
    {
        public void Dispose() => capture._scopes.Value = node.Parent;
    }

    private sealed class CapturingLogger(LogCapture capture, string category) : ILogger
    {
        public IDisposable BeginScope<TState>(TState state) where TState : notnull
        {
            var node = new ScopeNode(state, capture._scopes.Value);
            capture._scopes.Value = node;
            return new Scope(capture, node);
        }

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            ArgumentNullException.ThrowIfNull(formatter);
            IReadOnlyList<KeyValuePair<string, object?>> arguments =
                state is IEnumerable<KeyValuePair<string, object?>> pairs ? [.. pairs] : [];
            capture.Record(new CapturedLog(category, logLevel, eventId, formatter(state, exception), arguments,
                capture.OpenScopes(), exception));
        }
    }
}
