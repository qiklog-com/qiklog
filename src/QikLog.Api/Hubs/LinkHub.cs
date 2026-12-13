using Microsoft.AspNetCore.SignalR;
using QikLog.Api.Observability;
using QikLog.Core.Links;

namespace QikLog.Api.Hubs;

/// <summary>
/// Live stream of anonymous log links for pages on other sites (the embed component).
/// It needs no credential, because the link id is the secret, so it can only ever join
/// link groups. Tenant sources stay behind <see cref="LogHub"/>.
/// </summary>
public sealed class LinkHub : Hub
{
    public const string Path = "/hubs/links";

    /// <summary>A subscribe call is tiny. Anonymous callers get no room for more.</summary>
    public const int MaxMessageBytes = 1024;

    private const string LinkItemKey = "LinkId";

    public override Task OnConnectedAsync()
    {
        QikLogMetrics.SignalRConnections.Inc();
        return base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        QikLogMetrics.SignalRConnections.Dec();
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

        await Groups.AddToGroupAsync(Context.ConnectionId, LogHubGroups.ForLink(linkId));
        return true;
    }
}
