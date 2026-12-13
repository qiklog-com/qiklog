using System.Collections.Concurrent;

namespace QikLog.Api.Links;

/// <summary>
/// Counts open <see cref="QikLog.Api.Hubs.LinkHub"/> connections per address (in-process).
/// That hub takes no credential, so this is what keeps one address from holding sockets without end.
/// </summary>
public sealed class LinkConnectionLimiter
{
    private readonly ConcurrentDictionary<string, int> _open = new(StringComparer.Ordinal);

    public bool TryOpen(string clientKey, int limit)
    {
        while (true)
        {
            if (!_open.TryGetValue(clientKey, out var count))
            {
                if (_open.TryAdd(clientKey, 1))
                    return true;
                continue;
            }

            if (limit > 0 && count >= limit)
                return false;
            if (_open.TryUpdate(clientKey, count + 1, count))
                return true;
        }
    }

    public void Close(string clientKey)
    {
        while (_open.TryGetValue(clientKey, out var count))
        {
            var done = count <= 1
                ? _open.TryRemove(new KeyValuePair<string, int>(clientKey, count))
                : _open.TryUpdate(clientKey, count - 1, count);
            if (done)
                return;
        }
    }
}
