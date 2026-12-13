using Microsoft.Extensions.DependencyInjection;
using QikLog.Extensions.Logging;

namespace Microsoft.Extensions.Logging;

/// <summary>Extensions that send <c>ILogger</c> lines to QikLog.</summary>
public static class QikLogLoggingBuilderExtensions
{
    /// <summary>
    /// Send log lines to a log link, with no account or key. Anyone who has the link can
    /// read the lines, so use it while debugging and do not log secrets. A
    /// <c>CorrelationId</c> scope value ties the lines of one request together.
    /// Levels are set under <c>Logging:QikLog:LogLevel</c>, like any other provider.
    /// </summary>
    /// <param name="builder">The logging builder, e.g. <c>builder.Logging</c>.</param>
    /// <param name="link">The log link, e.g. <c>https://qiklog.com/l/k7mq2x9d4fab</c>.</param>
    /// <returns>The builder, for chaining.</returns>
    public static ILoggingBuilder AddQikLog(this ILoggingBuilder builder, string link)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var address = LinkSender.ParseLink(link);

        // A factory, so the container owns the provider and flushes it on shutdown.
        builder.Services.AddSingleton<ILoggerProvider>(_ => new QikLogLoggerProvider(new LinkSender(address)));
        return builder;
    }
}
