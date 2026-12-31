using System.Collections;

namespace ArturRios.Billing.Testing;

/// <summary>
/// The audit of what the provider under test logged during one check (the kit's BR-16, the contract's prohibition on
/// logging ids and secrets): no line may carry a sentinel the check made, a key or a secret of the fixture's, or a
/// body the kit sent. A line is read whole: its message, its arguments, its scopes and its exception.
/// </summary>
/// <remarks>
/// A value is looked for as it is, case and all, anywhere in a text: alone, or inside an address or a sentence. A
/// value of the fixture's, or a body, shorter than <see cref="ShortestValue"/> characters is not looked for: the
/// bodies <c>null</c> and <c>{}</c> are in lines that leak nothing. An argument or a scope is read as the text it
/// writes itself as and, when it is a list or holds named values, as each value in it, lists in lists down to
/// <see cref="DeepestValue"/>; an exception as its text, its inner exceptions' with it, and the data it carries.
/// The audit begins once the provider is registered and built: a line written before is the registration's.
/// </remarks>
/// <param name="logs">The check's log capture.</param>
/// <param name="sentinels">The check's sentinels.</param>
internal sealed class LogAudit(LogCapture logs, Sentinels sentinels)
{
    /// <summary>The fewest characters a value of the fixture's, or a body, has for the audit to look for it.</summary>
    public const int ShortestValue = 8;

    /// <summary>How many lists deep inside an argument or a scope the audit still reads a value.</summary>
    public const int DeepestValue = 4;

    /// <summary>What the rule expects, as a failure words it.</summary>
    public const string Expected =
        "no log line to carry a customer, subscription or checkout id, a reference, a key, a secret or a body the kit used";

    // The most values of one list the audit reads: a list a provider logs is short, and one that never ends must not
    // hang a check.
    private const int MostValues = 1000;

    private readonly Lock _gate = new();
    private readonly List<(string What, string Value)> _secrets = [];
    private readonly List<(string What, string Value)> _bodies = [];
    private readonly List<Call> _calls = [];
    private readonly int _registered = logs.Lines.Count;

    /// <summary>Whether a setting's name says it holds a key, a secret, a token or a password.</summary>
    public static bool NamesASecret(string settingName) =>
        new[] { "SECRET", "KEY", "TOKEN", "PASSWORD" }.Any(word =>
            settingName.Contains(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>Has the audit look for a key or a secret of the fixture's.</summary>
    /// <param name="what">What the value is, as a failure names it: "the fixture's webhook secret".</param>
    /// <param name="value">The value; one that is missing or shorter than <see cref="ShortestValue"/> is left out.</param>
    public void Watch(string what, string? value) => Add(_secrets, what, value);

    /// <summary>Has the audit look for a body the kit sent the provider.</summary>
    /// <param name="body">The raw body; one shorter than <see cref="ShortestValue"/> is left out.</param>
    public void Sent(string body) => Add(_bodies, "a webhook body the kit sent", body);

    /// <summary>Notes that the kit calls an operation of the provider, until the returned call is disposed.</summary>
    /// <param name="operation">The operation, as a failure names it.</param>
    /// <returns>The call, to dispose when the provider has answered.</returns>
    public IDisposable During(string operation)
    {
        var call = new Call(logs, operation);
        lock (_gate)
        {
            _calls.Add(call);
        }

        return call;
    }

    /// <summary>
    /// Fails the check, naming the kit's BR-16, the line's level and logger, the operation it was written during and
    /// the kind of value it carries, never the value, when a captured line carries one. The first such line is
    /// reported, and of what it carries, a secret of the fixture's before a body, and a body before a sentinel.
    /// </summary>
    public void Verify()
    {
        List<(string What, string Value)> forbidden;
        lock (_gate)
        {
            forbidden = [.. _secrets, .. _bodies, .. sentinels.Made.Select(made => (Named(made.Kind), made.Value))];
        }

        var lines = logs.Lines;
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            var parts = Parts(line);
            foreach (var (what, value) in forbidden)
            {
                foreach (var (part, texts) in parts)
                {
                    if (texts.Any(text => text.Contains(value, StringComparison.Ordinal)))
                    {
                        throw CheckLifecycle.Failure(KitRules.Logging, Expected,
                            $"a line logged at {line.Level} by '{line.Category}'{When(index)} carries {what} in {part}");
                    }
                }
            }
        }
    }

    private void Add(List<(string What, string Value)> watched, string what, string? value)
    {
        lock (_gate)
        {
            if (value is { Length: >= ShortestValue } && watched.All(known => known.Value != value))
            {
                watched.Add((what, value));
            }
        }
    }

    private static string Named(SentinelKinds kind) => kind switch
    {
        SentinelKinds.CustomerId => "a customer id",
        SentinelKinds.SubscriptionId => "a subscription id",
        SentinelKinds.CheckoutId => "a checkout id",
        SentinelKinds.Reference => "a reference",
        SentinelKinds.Key => "a key",
        _ => "a secret"
    };

    // When a line was written, worded to follow the logger's name: during the last call the kit began that had not
    // returned yet, while the provider was registered, or, for a line outside them, nothing.
    private string When(int index)
    {
        if (index < _registered)
        {
            return " while the provider was registered";
        }

        lock (_gate)
        {
            return _calls.LastOrDefault(call => call.Holds(index)) is { } during ? $" during {during.Operation}" : "";
        }
    }

    // The texts of a line, by the part of it they are in.
    private static List<(string Part, List<string> Texts)> Parts(CapturedLog line)
    {
        var exception = new List<string>();
        for (var thrown = line.Exception; thrown is not null; thrown = thrown.InnerException)
        {
            exception.AddRange(Texts(thrown.Data, 0));
        }

        exception.AddRange(Texts(line.Exception, 0));
        return
        [
            ("its message", [line.Message]),
            ("its arguments", [.. line.Arguments.SelectMany(argument => Texts(argument.Value, 0))]),
            ("its scopes", [.. line.Scopes.SelectMany(scope => Texts(scope, 0))]),
            ("its exception", exception)
        ];
    }

    // Every text a value shows: the one it writes itself as, and, for a list or a set of named values, the texts of
    // what it holds.
    private static IEnumerable<string> Texts(object? value, int depth)
    {
        switch (value)
        {
            case null:
                yield break;
            case string text:
                yield return text;
                yield break;
        }

        yield return Written(value);
        if (Pair(value) is { } pair)
        {
            foreach (var text in Texts(pair.Key, depth).Concat(Texts(pair.Value, depth)))
            {
                yield return text;
            }
        }
        else if (value is IEnumerable list && depth < DeepestValue)
        {
            foreach (var text in Held(list).SelectMany(held => Texts(held, depth + 1)))
            {
                yield return text;
            }
        }
    }

    // A value written as a logger writes it; nothing when it cannot be.
    private static string Written(object value)
    {
        try
        {
            return value.ToString() ?? "";
        }
        catch (Exception)
        {
            return "";
        }
    }

    // What a list holds, as far as it can be read.
    private static List<object?> Held(IEnumerable list)
    {
        var held = new List<object?>();
        try
        {
            foreach (var item in list)
            {
                if (held.Count == MostValues)
                {
                    break;
                }

                held.Add(item);
            }
        }
        catch (Exception)
        {
            // A list that cannot be read to its end shows what it gave before it failed.
        }

        return held;
    }

    // The name and the value of a named value, as a dictionary and a logger's state list them.
    private static (object? Key, object? Value)? Pair(object value)
    {
        if (value is DictionaryEntry entry)
        {
            return (entry.Key, entry.Value);
        }

        var type = value.GetType();
        return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(KeyValuePair<,>)
            ? (type.GetProperty(nameof(KeyValuePair<,>.Key))!.GetValue(value),
                type.GetProperty(nameof(KeyValuePair<,>.Value))!.GetValue(value))
            : null;
    }

    private sealed class Call(LogCapture logs, string operation) : IDisposable
    {
        private readonly int _from = logs.Lines.Count;
        private int _to = int.MaxValue;

        public string Operation => operation;

        public bool Holds(int line) => line >= _from && line < _to;

        // The call ends with the lines written when it first returns.
        public void Dispose() => _to = Math.Min(_to, logs.Lines.Count);
    }
}
