using Microsoft.Extensions.Logging;

namespace QikLog.Extensions.Logging;

[ProviderAlias("QikLog")]
internal sealed class QikLogLoggerProvider(LinkSender sender) : ILoggerProvider, ISupportExternalScope
{
    private const string CorrelationKey = "CorrelationId";

    private IExternalScopeProvider _scopes = new LoggerExternalScopeProvider();

    public ILogger CreateLogger(string categoryName) => new Logger(this);

    public void SetScopeProvider(IExternalScopeProvider scopeProvider) => _scopes = scopeProvider;

    public void Dispose() => sender.Dispose();

    /// <summary>The innermost CorrelationId in the current scopes, or null.</summary>
    private string? FindCorrelationId()
    {
        var found = new Box();
        _scopes.ForEachScope(
            static (scope, box) =>
            {
                if (scope is not IEnumerable<KeyValuePair<string, object?>> values)
                    return;

                foreach (var (key, value) in values)
                {
                    if (string.Equals(key, CorrelationKey, StringComparison.OrdinalIgnoreCase))
                        box.Value = value?.ToString();
                }
            },
            found);
        return found.Value;
    }

    private sealed class Box
    {
        public string? Value { get; set; }
    }

    private sealed class Logger(QikLogLoggerProvider provider) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => provider._scopes.Push(state);

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
                return;

            var message = formatter(state, exception);
            if (exception is not null)
                message = $"{message}\n{exception.GetType().Name}: {exception.Message}".TrimStart();
            if (!string.IsNullOrWhiteSpace(message))
                provider.Send(logLevel, message);
        }
    }

    private void Send(LogLevel level, string message) =>
        sender.Enqueue(new LinkLine(level, message, FindCorrelationId()));
}
