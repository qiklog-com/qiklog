using System.Net;
using System.Text;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using QikLog.Core;
using QikLog.Web.Components.Pages;
using QikLog.Web.Components.Shared;
using QikLog.Web.Services;
using Shouldly;
using Xunit;
using LogLevel = QikLog.Core.LogLevel;

namespace QikLog.Web.Tests;

/// <summary>
/// /embed/l/{id}?correlation=&lt;id&gt; shows one request, and ?theme=light|dark matches the host page.
/// </summary>
public sealed class EmbedLinkFilterTests : TestContext
{
    private const string LinkId = "k7mq2x9d4fab";
    private const string Cart = "01AAAAAAAAAAAAAAAAAAAAAA11";
    private const string Other = "01AAAAAAAAAAAAAAAAAAAAAA22";

    private const string TwoRequests =
        """
        [{"source":"s","level":"error","message":"GET /cart 500","timestamp":"2026-12-12T20:59:03Z","properties":{"CorrelationId":"01AAAAAAAAAAAAAAAAAAAAAA11"}},
         {"source":"s","level":"info","message":"SELECT cart","timestamp":"2026-12-12T20:59:03Z","properties":{"correlationid":"01AAAAAAAAAAAAAAAAAAAAAA11"}},
         {"source":"s","level":"info","message":"GET /other 200","timestamp":"2026-12-12T20:59:04Z","properties":{"CorrelationId":"01AAAAAAAAAAAAAAAAAAAAAA22"}},
         {"source":"s","level":"info","message":"no request","timestamp":"2026-12-12T20:59:05Z"}]
        """;

    private sealed class StubApi(string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
    }

    private IRenderedComponent<EmbedLink> RenderEmbed(string query, string history = TwoRequests)
    {
        new PlaygroundHarness().Install(this);
        Services.RemoveAll<QikLogApiClient>();
        Services.AddSingleton(new QikLogApiClient(new HttpClient(new StubApi(history)) { BaseAddress = new Uri("http://api.test/") }));

        Services.GetRequiredService<NavigationManager>().NavigateTo($"/embed/l/{LinkId}{query}");
        return RenderComponent<EmbedLink>(parameters => parameters.Add(p => p.Id, LinkId));
    }

    [Fact]
    public void Given_a_correlation_in_the_query_When_the_embed_renders_Then_only_that_request_shows()
    {
        // When
        var cut = RenderEmbed($"?correlation={Cart}");

        // Then: both lines of the cart request, nothing else
        cut.FindAll(".ql-tail-msg").Select(m => m.TextContent).ShouldBe(["GET /cart 500", "SELECT cart"]);
        cut.Find("[data-trace-filter] code").TextContent.ShouldBe(Cart);

        // Then: the host asked for one request, so the filter cannot be cleared
        cut.FindAll(".ql-trace-clear").ShouldBeEmpty();
    }

    [Fact]
    public void Given_no_correlation_When_the_embed_renders_Then_every_line_shows()
    {
        var cut = RenderEmbed("");

        cut.FindAll(".ql-tail-msg").Count.ShouldBe(4);
        cut.FindAll("[data-trace-filter]").ShouldBeEmpty();
    }

    [Theory]
    [InlineData("?correlation=")]
    [InlineData("?correlation=%3Cscript%3E")]
    [InlineData("?correlation=a%20b")]
    public void Given_an_invalid_correlation_When_the_embed_renders_Then_it_is_ignored(string query)
    {
        var cut = RenderEmbed(query);

        cut.FindAll(".ql-tail-msg").Count.ShouldBe(4);
        cut.FindAll("[data-trace-filter]").ShouldBeEmpty();
    }

    [Fact]
    public void Given_a_correlation_with_no_lines_yet_When_the_embed_renders_Then_it_waits_for_that_request()
    {
        var cut = RenderEmbed($"?correlation={Other}9", history: "[]");

        cut.Markup.ShouldContain($"Waiting for request <code>{Other}9</code>...");
    }

    [Fact]
    public void Given_a_correlation_When_lines_arrive_live_Then_only_matching_lines_are_painted()
    {
        // Given
        var cut = RenderEmbed($"?correlation={Other}", history: "[]");
        var panel = cut.FindComponent<LiveTailPanel>();

        // When: one line of each request arrives
        cut.InvokeAsync(() =>
        {
            panel.Instance.AppendForTests(Line("POST /pay 201", Cart));
            panel.Instance.AppendForTests(Line("GET /other 200", Other));
        });

        // Then
        cut.FindAll(".ql-tail-msg").Select(m => m.TextContent).ShouldBe(["GET /other 200"]);
    }

    [Theory]
    [InlineData("?theme=dark", "dark")]
    [InlineData("?theme=LIGHT", "light")]
    [InlineData("?theme=light&correlation=" + Cart, "light")]
    public void Given_a_theme_in_the_query_When_the_embed_renders_Then_the_panel_carries_it(string query, string theme)
    {
        var cut = RenderEmbed(query);

        cut.Find(".ql-live-tail").GetAttribute("data-ql-theme").ShouldBe(theme);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?theme=neon")]
    public void Given_no_or_unknown_theme_When_the_embed_renders_Then_the_default_look_is_kept(string query)
    {
        var cut = RenderEmbed(query);

        cut.Find(".ql-live-tail").HasAttribute("data-ql-theme").ShouldBeFalse();
    }

    private static LogEntry Line(string message, string correlation) =>
        new("s", LogLevel.Info, message, DateTimeOffset.UtcNow)
        {
            Properties = new Dictionary<string, string> { ["CorrelationId"] = correlation }
        };
}
