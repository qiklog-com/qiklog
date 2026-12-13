using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using QikLog.Api.Links;
using QikLog.Core;
using QikLog.Core.Links;
using QikLog.Infrastructure.Links;
using Shouldly;
using Xunit;

namespace QikLog.Api.Tests;

/// <summary>
/// Scenarios from docs/specs/embed-component.md for the anonymous link stream.
/// The host runs with auth enforcement on.
/// </summary>
public sealed class LinkHubTests : IAsyncLifetime
{
    private readonly QikLogApiWebApplicationFactory _factory = new();
    private HttpClient _client = null!;

    public Task InitializeAsync()
    {
        _client = _factory.CreateClient();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Given_no_credential_When_a_page_watches_a_link_Then_it_receives_only_that_links_lines()
    {
        // Given
        var mine = await CreateLinkAsync();
        var other = await CreateLinkAsync();
        var received = new List<string>();
        var gotMine = new TaskCompletionSource<LogEntry>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var connection = Connect();
        connection.On<LogEntry>("LogReceived", entry =>
        {
            lock (received)
                received.Add(entry.Message);
            if (entry.Message == "for me")
                gotMine.TrySetResult(entry);
        });
        await connection.StartAsync();
        (await connection.InvokeAsync<bool>("SubscribeLink", mine)).ShouldBeTrue();

        // When
        await SendAsync(other, "for someone else");
        await SendAsync(mine, "for me");
        var entry = await gotMine.Task.WaitAsync(TimeSpan.FromSeconds(10));

        // Then
        entry.Source.ShouldBe(LogLinkId.SourceFor(mine));
        lock (received)
            received.ShouldBe(["for me"]);
    }

    [Theory]
    [InlineData("demo")]
    [InlineData("source:demo")]
    [InlineData("tenant:aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa:source:demo")]
    [InlineData("")]
    [InlineData("zzzzzzzzzzzz")]
    public async Task Given_no_credential_When_anything_but_an_existing_link_is_asked_for_Then_it_is_refused(string id)
    {
        // Given
        await using var connection = Connect();
        await connection.StartAsync();

        // When / Then
        (await connection.InvokeAsync<bool>("SubscribeLink", id)).ShouldBeFalse();
    }

    [Fact]
    public async Task Given_no_credential_When_the_tenant_subscribe_is_called_Then_the_method_does_not_exist()
    {
        // Given
        await using var connection = Connect();
        await connection.StartAsync();

        // When / Then: tenant sources are only on the authenticated hub
        await Should.ThrowAsync<HubException>(() => connection.InvokeAsync("Subscribe", "demo"));
    }

    [Fact]
    public async Task Given_a_watched_link_When_the_same_connection_asks_for_another_Then_it_is_refused()
    {
        // Given
        var first = await CreateLinkAsync();
        var second = await CreateLinkAsync();
        await using var connection = Connect();
        await connection.StartAsync();
        (await connection.InvokeAsync<bool>("SubscribeLink", first)).ShouldBeTrue();

        // When / Then
        (await connection.InvokeAsync<bool>("SubscribeLink", second)).ShouldBeFalse();
    }

    [Fact]
    public void Given_an_address_at_its_limit_When_one_connection_closes_Then_one_more_can_open()
    {
        // Given
        var limiter = new LinkConnectionLimiter();
        limiter.TryOpen("a", 2).ShouldBeTrue();
        limiter.TryOpen("a", 2).ShouldBeTrue();
        limiter.TryOpen("a", 2).ShouldBeFalse();
        limiter.TryOpen("b", 2).ShouldBeTrue();

        // When
        limiter.Close("a");

        // Then
        limiter.TryOpen("a", 2).ShouldBeTrue();
        limiter.TryOpen("a", 2).ShouldBeFalse();
    }

    [Fact]
    public async Task Given_an_address_at_its_limit_When_it_connects_again_Then_the_connection_is_dropped()
    {
        // Given
        var limiter = _factory.Services.GetRequiredService<LinkConnectionLimiter>();
        var limit = new LogLinkOptions().ConnectionsPerIp;
        for (var i = 0; i < limit; i++)
            limiter.TryOpen("unknown", limit).ShouldBeTrue(); // TestServer has no remote address

        // When
        await using var connection = Connect();
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.Closed += _ =>
        {
            closed.TrySetResult();
            return Task.CompletedTask;
        };
        await connection.StartAsync();

        // Then
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    private HubConnection Connect() =>
        new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/links", options =>
            {
                options.SkipNegotiation = true;
                options.Transports = HttpTransportType.WebSockets;
                options.WebSocketFactory = async (context, ct) =>
                    await _factory.Server.CreateWebSocketClient().ConnectAsync(context.Uri, ct);
            })
            .Build();

    private async Task<string> CreateLinkAsync()
    {
        var response = await _client.PostAsync("/l", null);
        return (await response.Content.ReadFromJsonAsync<CreatedLink>())!.Id;
    }

    private Task<HttpResponseMessage> SendAsync(string id, string line) =>
        _client.PostAsync($"/l/{id}", new StringContent(line, Encoding.UTF8, "text/plain"));

    private sealed record CreatedLink(string Id);
}
