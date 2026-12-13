using System.Net;
using System.Net.Http.Json;
using Serilog.Debugging;
using Serilog.Events;
using Serilog.Formatting.Display;
using Serilog.Sinks.PeriodicBatching;

namespace QikLog.Serilog;

/// <summary>
/// Sends events to a log link: no account, no key. A <c>CorrelationId</c> property travels
/// with the line, so the tail can show one request from browser to database.
/// Failures go to <see cref="SelfLog"/> and are dropped, the same as <see cref="QikLogBatchedSink"/>.
/// </summary>
internal sealed class QikLogLinkSink(HttpClient http, Uri link) : IBatchedLogEventSink, IDisposable
{
    /// <summary>The longest line a link takes. Longer ones would be refused whole.</summary>
    internal const int MaxLineLength = 2048;

    private const string CorrelationProperty = "CorrelationId";

    /// <summary>Strings without quotes. RenderMessage quotes them, which makes SQL hard to read.</summary>
    private static readonly MessageTemplateTextFormatter Text = new("{Message:lj}");

    private bool _stopped;

    public async Task EmitBatchAsync(IEnumerable<LogEvent> batch)
    {
        foreach (var logEvent in batch)
        {
            if (_stopped)
                return;

            try
            {
                // JSON, because plain text would split multi-line SQL into one line per row.
                using var response = await http.PostAsJsonAsync(
                    AddressFor(logEvent),
                    new { message = MessageFor(logEvent) });
                if (response.IsSuccessStatusCode)
                    continue;

                SelfLog.WriteLine("QikLog link sink failed: {0} {1}", (int)response.StatusCode, response.ReasonPhrase);
                if (response.StatusCode is HttpStatusCode.PaymentRequired or HttpStatusCode.NotFound or HttpStatusCode.Gone)
                {
                    _stopped = true;
                    SelfLog.WriteLine("QikLog link sink stopped: the log link is full, unknown or expired.");
                }
            }
            catch (Exception ex)
            {
                SelfLog.WriteLine("QikLog link sink failed: {0}", ex);
            }
        }
    }

    public Task OnEmptyBatchAsync() => Task.CompletedTask;

    public void Dispose() => http.Dispose();

    private Uri AddressFor(LogEvent logEvent)
    {
        var query = $"?level={LevelName(logEvent.Level)}";
        if (logEvent.Properties.TryGetValue(CorrelationProperty, out var value)
            && value is ScalarValue { Value: { } id }
            && id.ToString() is { Length: > 0 } text)
        {
            query += $"&correlation={Uri.EscapeDataString(text)}";
        }

        return new Uri(link, query);
    }

    private static string MessageFor(LogEvent logEvent)
    {
        using var writer = new StringWriter();
        Text.Format(logEvent, writer);
        var message = writer.ToString();
        if (logEvent.Exception is { } exception)
            message += $"\n{exception.GetType().Name}: {exception.Message}";

        return message.Length <= MaxLineLength ? message : message[..(MaxLineLength - 3)] + "...";
    }

    private static string LevelName(LogEventLevel level) => level switch
    {
        LogEventLevel.Verbose => "trace",
        LogEventLevel.Debug => "debug",
        LogEventLevel.Warning => "warn",
        LogEventLevel.Error => "error",
        LogEventLevel.Fatal => "critical",
        _ => "info"
    };
}
