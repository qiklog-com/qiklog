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
