using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using QikLog.Core;

namespace QikLog.Cli.Tail;

internal enum FeedStatus
{
    /// <summary>First load, or getting the live connection back.</summary>
    Connecting,

    /// <summary>Lines are pushed as they land.</summary>
    Live,

    /// <summary>The live connection is down; the lines are read again every few seconds.</summary>
    Polling,

    /// <summary>The API cannot be reached. Still trying.</summary>
    Offline,

    /// <summary>The link is past its 24 hours. Final.</summary>
    Expired,

    /// <summary>No such link. Final.</summary>
    Missing
}

/// <summary>Something the feed has to tell the screen.</summary>
internal abstract record FeedEvent
{
    /// <summary>Everything the server has, oldest first. Replaces what is shown.</summary>
    public sealed record Snapshot(IReadOnlyList<LogEntry> Entries) : FeedEvent;

    /// <summary>One line pushed as it landed.</summary>
    public sealed record Pushed(LogEntry Entry) : FeedEvent;

    public sealed record Status(FeedStatus Value) : FeedEvent;
}

/// <summary>The live side of a link. An interface so tests can stand in for SignalR.</summary>
internal interface ILinkPush : IAsyncDisposable
{
    /// <summary>Connects and subscribes. Throws when it cannot.</summary>
    Task OpenAsync(Action<LogEntry> onLine, Action onClosed, CancellationToken ct);
}

/// <summary>
/// Follows one log link: reads what is there, then listens for more on the API's link hub
/// (no key: the link id is the secret). If the hub cannot be reached it re-reads on a timer.
/// Every read replaces what is shown, so nothing is lost or doubled across a reconnect.
/// The same plan as the embed's link-stream.ts.
/// </summary>
internal sealed class LinkFeed(
    LinkTarget target,
    int limit,
    string? correlation,
    HttpClient http,
    Func<LinkTarget, ILinkPush>? createPush = null,
    TimeSpan? pollEvery = null)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new LogLevelJsonConverter() }
    };

    private readonly Func<LinkTarget, ILinkPush> _createPush = createPush ?? (t => new SignalRLinkPush(t));
    private readonly TimeSpan _pollEvery = pollEvery ?? TimeSpan.FromSeconds(5);
    private readonly object _gate = new();
    private Action<FeedEvent> _emit = _ => { };
    private bool _syncing;
    private bool _again;
    private FeedStatus? _status;
    private bool _ended;

    public async Task RunAsync(Action<FeedEvent> emit, CancellationToken ct)
    {
        _emit = emit;
        SetStatus(FeedStatus.Connecting);
        await SyncAsync(ct);

        while (!ct.IsCancellationRequested && !_ended)
        {
            // A dropped connection is usually a blip or a deploy, so go straight back.
            while (await FollowAsync(ct))
            {
                SetStatus(FeedStatus.Connecting);
                await Wait(TimeSpan.FromMilliseconds(1000 + Random.Shared.Next(2000)), ct);
            }

            for (var i = 0; i < 6 && !ct.IsCancellationRequested && !_ended; i++)
            {
                SetStatus(FeedStatus.Polling);
                await Wait(_pollEvery, ct);
                await SyncAsync(ct);
            }
        }
    }

    /// <summary>Runs one live connection until it drops. False when it never went live.</summary>
    private async Task<bool> FollowAsync(CancellationToken ct)
    {
        if (ct.IsCancellationRequested || _ended)
            return false;

        var dropped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var push = _createPush(target);
        try
        {
            await push.OpenAsync(Receive, () => dropped.TrySetResult(), ct);
            // Anything that landed between the last read and the subscription.
            await SyncAsync(ct);
            if (ct.IsCancellationRequested || _ended)
                return false;
            SetStatus(FeedStatus.Live);
            await dropped.Task.WaitAsync(ct);
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return false;
        }
        catch
        {
            // No live connection from this network or this server. The caller polls instead.
            return false;
        }
    }

    private void Receive(LogEntry entry)
    {
        lock (_gate)
        {
            // A read is running and may or may not include this line. Read once more after it.
            if (_syncing)
            {
                _again = true;
                return;
            }
        }

        if (correlation is null || CorrelationId.Of(entry) == correlation)
            _emit(new FeedEvent.Pushed(entry));
    }

    private async Task SyncAsync(CancellationToken ct)
    {
        lock (_gate)
            _syncing = true;

        var retry = TimeSpan.FromSeconds(1);
        try
        {
            while (!ct.IsCancellationRequested && !_ended)
            {
                lock (_gate)
                    _again = false;

                var entries = await ReadAsync(ct);
                if (_ended)
                    return;
                if (entries is null)
                {
                    SetStatus(FeedStatus.Offline);
                    await Wait(retry, ct);
                    retry = TimeSpan.FromSeconds(Math.Min(retry.TotalSeconds * 2, 30));
                    continue;
                }

                _emit(new FeedEvent.Snapshot(entries));
                retry = TimeSpan.FromSeconds(1);
                lock (_gate)
                {
                    if (!_again)
                        return;
                }
            }
        }
        finally
        {
            lock (_gate)
                _syncing = false;
        }
    }

    /// <summary>The stored lines, or null when the server could not answer. Ends the feed on 404 and 410.</summary>
    private async Task<IReadOnlyList<LogEntry>?> ReadAsync(CancellationToken ct)
    {
        var url = $"{target.Api}/l/{target.Id}/lines?limit={limit}";
        if (correlation is not null)
            url += $"&correlation={Uri.EscapeDataString(correlation)}";
        try
        {
            using var response = await http.GetAsync(url, ct);
            if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
            {
                _ended = true;
                SetStatus(response.StatusCode == HttpStatusCode.Gone ? FeedStatus.Expired : FeedStatus.Missing);
                return null;
            }

            if (!response.IsSuccessStatusCode)
                return null;
            return await response.Content.ReadFromJsonAsync<List<LogEntry>>(Json, ct) ?? [];
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or NotSupportedException or TaskCanceledException)
        {
            return null;
        }
    }

    private void SetStatus(FeedStatus status)
    {
        if (_status == status)
            return;
        _status = status;
        _emit(new FeedEvent.Status(status));
    }

    private static async Task Wait(TimeSpan delay, CancellationToken ct)
    {
        try
        {
            await Task.Delay(delay, ct);
        }
        catch (OperationCanceledException)
        {
            // stopping
        }
    }
}

/// <summary>Live lines from the API's link hub. See src/QikLog.Api/Hubs/LinkHub.cs.</summary>
internal sealed class SignalRLinkPush(LinkTarget target) : ILinkPush
{
    private readonly HubConnection _hub = new HubConnectionBuilder()
        .WithUrl($"{target.Api}/hubs/links", options =>
        {
            // The hub is WebSockets only, so there is nothing to negotiate.
            options.SkipNegotiation = true;
            options.Transports = HttpTransportType.WebSockets;
        })
        .AddJsonProtocol(options =>
        {
            options.PayloadSerializerOptions.Converters.Add(new LogLevelJsonConverter());
            options.PayloadSerializerOptions.PropertyNameCaseInsensitive = true;
        })
        .Build();

    public async Task OpenAsync(Action<LogEntry> onLine, Action onClosed, CancellationToken ct)
    {
        _hub.On<LogEntry>("LogReceived", onLine);
        _hub.Closed += _ =>
        {
            onClosed();
            return Task.CompletedTask;
        };
        await _hub.StartAsync(ct);
        if (!await _hub.InvokeAsync<bool>("SubscribeLink", target.Id, ct))
            throw new InvalidOperationException("subscription refused");
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await _hub.DisposeAsync();
        }
        catch
        {
            // already closed
        }
    }
}
