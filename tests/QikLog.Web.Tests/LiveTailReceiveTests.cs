using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;
using QikLog.Core;
using QikLog.Web.Components.Shared;
using Shouldly;
using Xunit;
using LogLevel = QikLog.Core.LogLevel;

namespace QikLog.Web.Tests;

public sealed class LiveTailReceiveTests : TestContext
{
    [Fact]
    public async Task Given_a_line_arrived_handler_When_the_hub_delivers_a_line_off_the_dispatcher_Then_the_handler_runs_and_the_line_shows()
    {
        // Given: a compact tail (the playground's) whose parent listens for lines
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddFluentUIComponents();
        Services.AddSingleton<Microsoft.Extensions.Options.IOptions<QikLogOptions>>(
            Microsoft.Extensions.Options.Options.Create(new QikLogOptions { ApiBaseUrl = "" }));
        Services.AddSingleton(new QikLog.Web.Services.QikLogApiClient(new HttpClient()));
        Services.AddSingleton<Microsoft.AspNetCore.Http.IHttpContextAccessor>(new Microsoft.AspNetCore.Http.HttpContextAccessor());
        Services.AddSingleton<Microsoft.Extensions.Logging.ILogger<LiveTailPanel>>(
            Microsoft.Extensions.Logging.Abstractions.NullLogger<LiveTailPanel>.Instance);
        // (A component, like Home: its handler re-renders it, which must happen on the dispatcher.)
        var host = RenderComponent<ListeningHost>();
        var panel = host.FindComponent<LiveTailPanel>();

        // When: SignalR hands over a line on its own thread, as it does in production
        await Task.Run(() => panel.Instance.Receive(new LogEntry("demo-ab12", LogLevel.Info, "hello from curl", DateTimeOffset.UtcNow)));

        // Then: the parent heard it and the line is painted by the flush loop
        host.WaitForAssertion(() => host.Instance.Seen.ShouldBe(["hello from curl"]), TimeSpan.FromSeconds(5));
        host.WaitForAssertion(() => host.Markup.ShouldContain("hello from curl"), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Given_a_compact_tail_that_groups_requests_When_lines_of_one_request_arrive_Then_they_fold_into_one_card()
    {
        // Given: the playground's tail: compact, with request cards turned on
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddFluentUIComponents();
        Services.AddSingleton<Microsoft.Extensions.Options.IOptions<QikLogOptions>>(
            Microsoft.Extensions.Options.Options.Create(new QikLogOptions { ApiBaseUrl = "" }));
        Services.AddSingleton(new QikLog.Web.Services.QikLogApiClient(new HttpClient()));
        Services.AddSingleton<Microsoft.AspNetCore.Http.IHttpContextAccessor>(new Microsoft.AspNetCore.Http.HttpContextAccessor());
        Services.AddSingleton<Microsoft.Extensions.Logging.ILogger<LiveTailPanel>>(
            Microsoft.Extensions.Logging.Abstractions.NullLogger<LiveTailPanel>.Instance);
        var cut = RenderComponent<LiveTailPanel>(p => p
            .Add(x => x.Source, "demo-ab12")
            .Add(x => x.Compact, true)
            .Add(x => x.GroupRequests, true));
        var id = new Dictionary<string, string> { ["CorrelationId"] = "01M9RZ76Y4N1MVQ29AN89X9AE4" };

        // When
        await cut.InvokeAsync(() =>
        {
            cut.Instance.AppendForTests(new LogEntry("demo-ab12", LogLevel.Info, "Loading orders", DateTimeOffset.UtcNow, id));
            cut.Instance.AppendForTests(new LogEntry("demo-ab12", LogLevel.Info, "GET /api/orders 200 790ms", DateTimeOffset.UtcNow, id));
            cut.Instance.AppendForTests(new LogEntry("demo-ab12", LogLevel.Critical, "no request", DateTimeOffset.UtcNow));
        });

        // Then: one card for the request, one flat row for the other line
        cut.FindAll(".ql-req").Count.ShouldBe(1);
        cut.Find(".ql-req-title").TextContent.ShouldBe("GET /api/orders");
        cut.FindAll(".ql-tail-row").Count.ShouldBe(1);
    }

    [Fact]
    public async Task Given_a_tail_When_lines_arrive_Then_it_scrolls_to_follow_them()
    {
        // Given: the playground's tail
        var cut = RenderTail(p => p.Add(x => x.Source, "demo-ab12").Add(x => x.Compact, true));

        // When: SignalR delivers a line
        await Task.Run(() => cut.Instance.Receive(new LogEntry("demo-ab12", LogLevel.Info, "new line", DateTimeOffset.UtcNow)));

        // Then: after the line is painted the browser is asked to follow it (without forcing)
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("new line"), TimeSpan.FromSeconds(5));
        cut.WaitForAssertion(() =>
        {
            var follow = JSInterop.Invocations["qiklogTailFollow"];
            follow.ShouldNotBeEmpty();
            follow[^1].Arguments[1].ShouldBe(false);
        }, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Given_auto_scroll_is_switched_off_When_lines_arrive_Then_the_tail_does_not_scroll()
    {
        // Given: the full tail with its Auto-scroll switch turned off
        var cut = RenderTail(p => p.Add(x => x.Source, "api"));
        var autoScroll = cut.FindComponents<FluentSwitch>()[0];
        autoScroll.Markup.ShouldContain("Auto-scroll");
        await cut.InvokeAsync(() => autoScroll.Instance.ValueChanged.InvokeAsync(false));
        var before = JSInterop.Invocations["qiklogTailFollow"].Count;

        // When: a line arrives and is painted
        await Task.Run(() => cut.Instance.Receive(new LogEntry("api", LogLevel.Info, "quiet line", DateTimeOffset.UtcNow)));
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("quiet line"), TimeSpan.FromSeconds(5));

        // Then: nothing scrolls
        JSInterop.Invocations["qiklogTailFollow"].Count.ShouldBe(before);
    }

    [Fact]
    public async Task Given_auto_scroll_was_off_When_the_viewer_turns_it_on_Then_the_tail_jumps_to_the_newest_line()
    {
        // Given: the full tail, Auto-scroll off, with a line on screen
        var cut = RenderTail(p => p.Add(x => x.Source, "api"));
        var autoScroll = cut.FindComponents<FluentSwitch>()[0];
        await cut.InvokeAsync(() => autoScroll.Instance.ValueChanged.InvokeAsync(false));
        await cut.InvokeAsync(() => cut.Instance.AppendForTests(new LogEntry("api", LogLevel.Info, "older", DateTimeOffset.UtcNow)));

        // When: the viewer turns it back on
        await cut.InvokeAsync(() => autoScroll.Instance.ValueChanged.InvokeAsync(true));

        // Then: the browser is told to jump down even if the viewer had scrolled up
        cut.WaitForAssertion(() =>
            JSInterop.Invocations["qiklogTailFollow"].ShouldContain(call => (bool)call.Arguments[1]! == true),
            TimeSpan.FromSeconds(5));
    }

    private IRenderedComponent<LiveTailPanel> RenderTail(Action<ComponentParameterCollectionBuilder<LiveTailPanel>> parameters)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddFluentUIComponents();
        Services.AddSingleton<Microsoft.Extensions.Options.IOptions<QikLogOptions>>(
            Microsoft.Extensions.Options.Options.Create(new QikLogOptions { ApiBaseUrl = "" }));
        Services.AddSingleton(new QikLog.Web.Services.QikLogApiClient(new HttpClient()));
        Services.AddSingleton<Microsoft.AspNetCore.Http.IHttpContextAccessor>(new Microsoft.AspNetCore.Http.HttpContextAccessor());
        Services.AddSingleton<Microsoft.Extensions.Logging.ILogger<LiveTailPanel>>(
            Microsoft.Extensions.Logging.Abstractions.NullLogger<LiveTailPanel>.Instance);
        return RenderComponent(parameters);
    }

    [Fact]
    public async Task Given_a_compact_embed_When_lines_of_one_request_arrive_Then_rows_stay_flat()
    {
        // Given: an embed's tail (compact, no GroupRequests)
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddFluentUIComponents();
        Services.AddSingleton<Microsoft.Extensions.Options.IOptions<QikLogOptions>>(
            Microsoft.Extensions.Options.Options.Create(new QikLogOptions { ApiBaseUrl = "" }));
        Services.AddSingleton(new QikLog.Web.Services.QikLogApiClient(new HttpClient()));
        Services.AddSingleton<Microsoft.AspNetCore.Http.IHttpContextAccessor>(new Microsoft.AspNetCore.Http.HttpContextAccessor());
        Services.AddSingleton<Microsoft.Extensions.Logging.ILogger<LiveTailPanel>>(
            Microsoft.Extensions.Logging.Abstractions.NullLogger<LiveTailPanel>.Instance);
        var cut = RenderComponent<LiveTailPanel>(p => p.Add(x => x.Source, "s").Add(x => x.Compact, true));
        var id = new Dictionary<string, string> { ["CorrelationId"] = "01M9RZ76Y4N1MVQ29AN89X9AE4" };

        // When
        await cut.InvokeAsync(() =>
        {
            cut.Instance.AppendForTests(new LogEntry("s", LogLevel.Info, "a", DateTimeOffset.UtcNow, id));
            cut.Instance.AppendForTests(new LogEntry("s", LogLevel.Info, "b", DateTimeOffset.UtcNow, id));
        });

        // Then
        cut.FindAll(".ql-req").ShouldBeEmpty();
        cut.FindAll(".ql-tail-row").Count.ShouldBe(2);
    }

    /// <summary>Hosts a compact tail and records each line, the way Home does.</summary>
    private sealed class ListeningHost : ComponentBase
    {
        public List<string> Seen { get; } = [];

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<LiveTailPanel>(0);
            builder.AddAttribute(1, nameof(LiveTailPanel.Source), "demo-ab12");
            builder.AddAttribute(2, nameof(LiveTailPanel.Compact), true);
            builder.AddAttribute(3, nameof(LiveTailPanel.LineArrived),
                EventCallback.Factory.Create<LogEntry>(this, entry => Seen.Add(entry.Message)));
            builder.CloseComponent();
        }
    }
}
