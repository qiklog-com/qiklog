using LogLevel = QikLog.Core.LogLevel;

namespace QikLog.Web.Demo;

/// <summary>Posts one playground line to the ingest API. The credential stays on the server.</summary>
public interface IDemoIngest
{
    /// <summary>
    /// Returns true when the API accepts the line with 202. A <paramref name="correlationId"/>
    /// is sent as the line's CorrelationId property, which ties it to a request.
    /// </summary>
    Task<bool> SendAsync(string source, LogLevel level, string message, CancellationToken cancellationToken, string? correlationId = null);
}
