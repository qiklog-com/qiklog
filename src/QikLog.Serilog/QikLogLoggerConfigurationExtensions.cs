using System.Net.Http.Headers;
using Serilog.Configuration;
using Serilog.Sinks.PeriodicBatching;
using QikLog.Serilog;

namespace Serilog;

/// <summary>Extensions that wire QikLog ingest into <c>WriteTo</c>.</summary>
public static class QikLogLoggerConfigurationExtensions
{
    /// <summary>
    /// Send log events to QikLog via <c>POST /v1/logs</c> (same JSON and Bearer
    /// key as <c>qiklog send</c>). Failures are written to Serilog SelfLog and dropped.
    /// </summary>
    /// <param name="loggerSinkConfiguration">The Serilog <c>WriteTo</c> configuration.</param>
    /// <param name="apiUrl">API origin, e.g. <c>https://api.qiklog.com</c>.</param>
    /// <param name="apiKey">Ingest key. Sent as <c>Authorization: Bearer</c>.</param>
    /// <param name="source">QikLog source name (e.g. <c>demo</c>).</param>
    /// <param name="batchSizeLimit">Max events per flush. Default 50.</param>
    /// <param name="flushInterval">Max wait before a partial batch flushes. Default 2 seconds.</param>
    /// <returns>The logger configuration, for chaining.</returns>
    public static LoggerConfiguration QikLog(
        this LoggerSinkConfiguration loggerSinkConfiguration,
        string apiUrl,
        string apiKey,
        string source,
        int batchSizeLimit = 50,
        TimeSpan? flushInterval = null)
    {
        ArgumentNullException.ThrowIfNull(loggerSinkConfiguration);
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        var http = CreateClient(apiUrl, apiKey, handler: null);
        var sink = new QikLogBatchedSink(http, source.Trim(), ownsHttp: true);
        return Attach(loggerSinkConfiguration, sink, batchSizeLimit, flushInterval);
    }

    /// <summary>
    /// Send log events to a log link, with no account or key. Anyone who has the link can
    /// read the lines, so use it while debugging and do not log secrets. A
    /// <c>CorrelationId</c> property ties the lines of one request together.
    /// </summary>
    /// <param name="loggerSinkConfiguration">The Serilog <c>WriteTo</c> configuration.</param>
    /// <param name="link">The log link, e.g. <c>https://qiklog.com/l/k7mq2x9d4fab</c>.</param>
    /// <returns>The logger configuration, for chaining.</returns>
    public static LoggerConfiguration QikLog(this LoggerSinkConfiguration loggerSinkConfiguration, string link) =>
        QikLog(loggerSinkConfiguration, link, handler: null);

    /// <summary>Test hook: a log link and an <see cref="HttpMessageHandler"/>.</summary>
    internal static LoggerConfiguration QikLog(
        this LoggerSinkConfiguration loggerSinkConfiguration,
        string link,
        HttpMessageHandler? handler)
    {
        ArgumentNullException.ThrowIfNull(loggerSinkConfiguration);
        if (!Uri.TryCreate(link?.Trim().TrimEnd('/'), UriKind.Absolute, out var address)
            || address.Scheme is not ("https" or "http")
            || !address.AbsolutePath.StartsWith("/l/", StringComparison.Ordinal))
        {
            throw new ArgumentException("Expected a log link such as https://qiklog.com/l/k7mq2x9d4fab.", nameof(link));
        }

        var sink = new QikLogLinkSink(
            CreateClient(address.GetLeftPart(UriPartial.Authority), apiKey: null, handler),
            new Uri(address.GetLeftPart(UriPartial.Path)));
        // A short wait, so server lines land close to the browser line of the same request.
        return Attach(loggerSinkConfiguration, sink, batchSizeLimit: 50, TimeSpan.FromMilliseconds(200));
    }

    /// <summary>Test hook: inject an <see cref="HttpMessageHandler"/>.</summary>
    internal static LoggerConfiguration QikLog(
        this LoggerSinkConfiguration loggerSinkConfiguration,
        string apiUrl,
        string apiKey,
        string source,
        HttpMessageHandler handler,
        int batchSizeLimit,
        TimeSpan flushInterval)
    {
        ArgumentNullException.ThrowIfNull(loggerSinkConfiguration);
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        var http = CreateClient(apiUrl, apiKey, handler);
        var sink = new QikLogBatchedSink(http, source.Trim(), ownsHttp: true);
        return Attach(loggerSinkConfiguration, sink, batchSizeLimit, flushInterval);
    }

    private static HttpClient CreateClient(string apiUrl, string? apiKey, HttpMessageHandler? handler)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiUrl);

        var http = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
        http.BaseAddress = new Uri(apiUrl.TrimEnd('/') + "/", UriKind.Absolute);
        http.Timeout = TimeSpan.FromSeconds(10);
        http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        var key = apiKey?.Trim();
        if (!string.IsNullOrWhiteSpace(key))
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);

        return http;
    }

    private static LoggerConfiguration Attach(
        LoggerSinkConfiguration loggerSinkConfiguration,
        IBatchedLogEventSink sink,
        int batchSizeLimit,
        TimeSpan? flushInterval)
    {
        var options = new PeriodicBatchingSinkOptions
        {
            BatchSizeLimit = batchSizeLimit < 1 ? 1 : batchSizeLimit,
            Period = flushInterval ?? TimeSpan.FromSeconds(2),
            QueueLimit = 10_000,
            EagerlyEmitFirstEvent = true
        };

        return loggerSinkConfiguration.Sink(new PeriodicBatchingSink(sink, options));
    }
}
