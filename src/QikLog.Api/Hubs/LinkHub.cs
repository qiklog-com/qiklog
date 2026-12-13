using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using QikLog.Api.Links;
using QikLog.Api.Observability;
using QikLog.Core.Links;
using QikLog.Infrastructure.Links;

namespace QikLog.Api.Hubs;

/// <summary>
/// Live stream of anonymous log links for pages on other sites (the embed component).
/// It needs no credential, because the link id is the secret, so it can only ever join
/// link groups. Tenant sources stay behind <see cref="LogHub"/>.
/// </summary>
public sealed class LinkHub(
    ILogLinkService links,
    LinkConnectionLimiter limiter,
    IOptions<LogLinkOptions> options) : Hub
{
    public const string Path = "/hubs/links";

    /// <summary>A subscribe call is tiny. Anonymous callers get no room for more.</summary>
    public const int MaxMessageBytes = 1024;

    private const string LinkItemKey = "LinkId";
    private const string ClientItemKey = "Client";

    public override Task OnConnectedAsync()
    {
        var client = Context.GetHttpContext()?.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        if (!limiter.TryOpen(client, options.Value.ConnectionsPerIp))
        {
            Context.Abort();
            return Task.CompletedTask;
        }

        Context.Items[ClientItemKey] = client;
        QikLogMetrics.SignalRConnections.Inc();
        return base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        // Absent when the connection was refused, and then nothing was counted.
        if (Context.Items.TryGetValue(ClientItemKey, out var value) && value is string client)
        {
            limiter.Close(client);
            QikLogMetrics.SignalRConnections.Dec();
        }

        return base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// Joins one link's stream. One link per connection, so a connection cannot collect groups.
    /// Returns false when refused. It does not throw, because SignalR logs a thrown error with
    /// its stack and anonymous callers should not be able to fill the log.
    /// </summary>
    public async Task<bool> SubscribeLink(string linkId)
    {
        if (!LogLinkId.IsValid(linkId) || !Context.Items.TryAdd(LinkItemKey, linkId))
            return false;

        var link = await links.ReadAsync(linkId, limit: 1, Context.ConnectionAborted);
        if (link.Status != LogLinkStatus.Ok)
            return false;

        await Groups.AddToGroupAsync(Context.ConnectionId, LogHubGroups.ForLink(linkId));
        return true;
    }
}
