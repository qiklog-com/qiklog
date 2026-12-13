using System.Net;
using System.Net.Http.Json;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;

namespace QikLog.Extensions.Logging;

internal sealed record LinkLine(LogLevel Level, string Message, string? CorrelationId);

/// <summary>
/// Sends lines to a log link from one background task, in order. Logging never waits for
/// the network and never throws into the app. A line that cannot be sent is dropped, and
/// the first problem is written to stderr.
/// </summary>
internal sealed class LinkSender : IDisposable
{
    /// <summary>The longest line a link takes. Longer ones would be refused whole.</summary>
    internal const int MaxLineLength = 2048;

    private const int QueueLimit = 10_000;
    private static readonly TimeSpan FlushTimeout = TimeSpan.FromSeconds(2);

    private readonly Uri _link;
    private readonly HttpClient _http;
    private readonly TextWriter _problems;
    private readonly CancellationTokenSource _stop = new();
    private readonly Channel<LinkLine> _queue = Channel.CreateBounded<LinkLine>(
        new BoundedChannelOptions(QueueLimit) { SingleReader = true });
    private readonly Task _sending;
    private int _reported;
    private volatile bool _closed;

    public LinkSender(Uri link, HttpMessageHandler? handler = null, TextWriter? problems = null)
    {
        _link = link;
        _problems = problems ?? Console.Error;
        // No trace headers: these calls are not part of the request being logged.
        _http = new HttpClient(handler ?? new SocketsHttpHandler { ActivityHeadersPropagator = null })
        {
            Timeout = TimeSpan.FromSeconds(10)
        };
        _sending = Task.Run(SendAllAsync);
    }

    public static Uri ParseLink(string? link)
    {
        if (!Uri.TryCreate(link?.Trim().TrimEnd('/'), UriKind.Absolute, out var address)
            || address.Scheme is not ("https" or "http")
            || !address.AbsolutePath.StartsWith("/l/", StringComparison.Ordinal))
        {
            throw new ArgumentException("Expected a log link such as https://qiklog.com/l/k7mq2x9d4fab.", nameof(link));
        }

        return new Uri(address.GetLeftPart(UriPartial.Path));
    }

    public void Enqueue(LinkLine line)
    {
        // False when the queue is full, or closed because the link is finished.
        if (!_queue.Writer.TryWrite(line) && !_closed)
            Report("lines are arriving faster than they can be sent, so some are dropped.");
    }

    private async Task SendAllAsync()
    {
        try
        {
            await foreach (var line in _queue.Reader.ReadAllAsync(_stop.Token))
            {
                if (await SendAsync(line))
                    continue;

                Close();
                while (_queue.Reader.TryRead(out _))
                {
                }

                return;
            }
        }
        catch (OperationCanceledException)
        {
            // Shutting down and out of time.
        }
    }

    /// <summary>False when the link will never take another line.</summary>
    private async Task<bool> SendAsync(LinkLine line)
    {
        try
        {
            // JSON, because plain text would split multi-line SQL into one line per row.
            using var response = await _http.PostAsJsonAsync(
                AddressFor(line),
                new { message = Shorten(line.Message) },
                _stop.Token);
            if (response.StatusCode is HttpStatusCode.PaymentRequired or HttpStatusCode.NotFound or HttpStatusCode.Gone)
            {
                _problems.WriteLine("QikLog: the log link is full, unknown or expired, so logging to it has stopped.");
                return false;
            }

            if (!response.IsSuccessStatusCode)
                Report($"a line was refused with status {(int)response.StatusCode}.");
        }
        catch (Exception ex) when (!_stop.IsCancellationRequested)
        {
            Report($"a line could not be sent: {ex.Message}");
        }

        return true;
    }

    private Uri AddressFor(LinkLine line)
    {
        var query = $"?level={LevelName(line.Level)}";
        if (!string.IsNullOrEmpty(line.CorrelationId))
            query += $"&correlation={Uri.EscapeDataString(line.CorrelationId)}";
        return new Uri(_link, query);
    }

    /// <summary>Once, so an outage does not fill stderr.</summary>
    private void Report(string problem)
    {
        if (Interlocked.Exchange(ref _reported, 1) == 0)
            _problems.WriteLine($"QikLog: {problem} This is reported once.");
    }

    private static string Shorten(string message) =>
        message.Length <= MaxLineLength ? message : message[..(MaxLineLength - 3)] + "...";

    private static string LevelName(LogLevel level) => level switch
    {
        LogLevel.Trace => "trace",
        LogLevel.Debug => "debug",
        LogLevel.Warning => "warn",
        LogLevel.Error => "error",
        LogLevel.Critical => "critical",
        _ => "info"
    };

    private void Close()
    {
        _closed = true;
        _queue.Writer.TryComplete();
    }

    public void Dispose()
    {
        Close();
        // ILoggerProvider is disposed synchronously. This is the only wait, and it is bounded.
        if (!_sending.Wait(FlushTimeout))
        {
            _stop.Cancel();
            _sending.Wait(FlushTimeout);
        }

        _http.Dispose();
        _stop.Dispose();
    }
}
