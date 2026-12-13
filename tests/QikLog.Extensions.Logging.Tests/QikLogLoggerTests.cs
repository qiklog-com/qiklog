using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Xunit;

namespace QikLog.Extensions.Logging.Tests;

/// <summary>Scenarios from docs/specs/browser-trace.md for <c>AddQikLog(link)</c>.</summary>
public sealed class QikLogLoggerTests
{
    private const string Link = "https://qiklog.com/l/k7mq2x9d4fab";

    private sealed class Recorder : HttpMessageHandler
    {
        public List<(string Url, string Message)> Lines { get; } = [];

        public Func<CancellationToken, Task<HttpResponseMessage>> Respond { get; set; } =
            _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Accepted));

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            var message = JsonDocument.Parse(body).RootElement.GetProperty("message").GetString()!;
            lock (Lines)
                Lines.Add((request.RequestUri!.AbsoluteUri, message));
            return await Respond(cancellationToken);
        }
    }

    private readonly Recorder _recorder = new();
    private readonly StringWriter _problems = new();

    private ILoggerFactory CreateFactory(params (string Key, string Value)[] settings) =>
        LoggerFactory.Create(logging =>
        {
            logging.AddConfiguration(new ConfigurationBuilder()
                .AddInMemoryCollection(settings.ToDictionary(s => s.Key, s => (string?)s.Value))
                .Build());
            logging.Services.AddSingleton<ILoggerProvider>(_ =>
                new QikLogLoggerProvider(new LinkSender(new Uri(Link), _recorder, _problems)));
        });

    [Fact]
    public void Given_a_request_scope_When_lines_are_logged_Then_each_carries_its_id_and_level_in_order()
    {
        // Given / When: what the documented middleware does. Dispose flushes.
        using (var factory = CreateFactory())
        {
            var log = factory.CreateLogger("app");
            using (log.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = "01ARYZ6S41TSV4RRFFQ69G5FAV" }))
            using (log.BeginScope("an unrelated scope"))
            {
                factory.CreateLogger("ef").LogInformation("Executed DbCommand ({Elapsed}ms)\nSELECT \"Id\"\nFROM Links", 3);
                log.LogError(new InvalidOperationException("link was null"), "create failed");
            }

            log.LogWarning("outside");
        }

        // Then: multi-line SQL is one line
        _recorder.Lines.ShouldBe(
        [
            ($"{Link}?level=info&correlation=01ARYZ6S41TSV4RRFFQ69G5FAV", "Executed DbCommand (3ms)\nSELECT \"Id\"\nFROM Links"),
            ($"{Link}?level=error&correlation=01ARYZ6S41TSV4RRFFQ69G5FAV", "create failed\nInvalidOperationException: link was null"),
            ($"{Link}?level=warn", "outside")
        ]);
        _problems.ToString().ShouldBeEmpty();
    }

    [Fact]
    public void Given_levels_for_qiklog_only_When_logging_Then_only_those_lines_are_sent()
    {
        // Given: the app keeps EF Core quiet everywhere else
        using (var factory = CreateFactory(
                   ("LogLevel:Default", "Warning"),
                   ("QikLog:LogLevel:Microsoft.EntityFrameworkCore.Database.Command", "Information")))
        {
            // When
            factory.CreateLogger("Microsoft.EntityFrameworkCore.Database.Command").LogInformation("SELECT 1");
            factory.CreateLogger("Microsoft.EntityFrameworkCore.Query").LogInformation("noise");
        }

        // Then
        _recorder.Lines.ShouldHaveSingleItem().Message.ShouldBe("SELECT 1");
    }

    [Fact]
    public void Given_a_line_over_the_limit_When_sent_Then_it_is_shortened()
    {
        // Given / When
        using (var factory = CreateFactory())
            factory.CreateLogger("app").LogInformation("{Text}", new string('x', 5000));

        // Then
        var message = _recorder.Lines.ShouldHaveSingleItem().Message;
        message.Length.ShouldBe(LinkSender.MaxLineLength);
        message.ShouldEndWith("x...");
    }

    [Theory]
    [InlineData(HttpStatusCode.PaymentRequired)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.Gone)]
    public void Given_a_finished_link_When_logging_Then_it_sends_once_says_so_and_stops(HttpStatusCode status)
    {
        // Given
        _recorder.Respond = _ => Task.FromResult(new HttpResponseMessage(status));

        // When
        using (var factory = CreateFactory())
        {
            var log = factory.CreateLogger("app");
            for (var i = 0; i < 20; i++)
                log.LogInformation("line {Number}", i);
        }

        // Then
        _recorder.Lines.ShouldHaveSingleItem();
        _problems.ToString().ShouldContain("stopped");
    }

    [Fact]
    public void Given_an_outage_When_logging_Then_the_app_is_fine_later_lines_are_tried_and_it_is_reported_once()
    {
        // Given
        _recorder.Respond = _ => throw new HttpRequestException("connection refused");

        // When
        using (var factory = CreateFactory())
        {
            var log = factory.CreateLogger("app");
            Should.NotThrow(() => log.LogInformation("one"));
            Should.NotThrow(() => log.LogInformation("two"));
        }

        // Then
        _recorder.Lines.Count.ShouldBe(2);
        var reported = _problems.ToString();
        reported.ShouldContain("connection refused");
        reported.Split("QikLog:").Length.ShouldBe(2);
    }

    [Fact]
    public void Given_qiklog_hangs_When_logging_and_shutting_down_Then_the_app_is_not_held_up()
    {
        // Given
        _recorder.Respond = async ct =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage(HttpStatusCode.Accepted);
        };
        var factory = CreateFactory();

        // When: more lines than the queue holds, then shutdown
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var log = factory.CreateLogger("app");
        for (var i = 0; i < 10_100; i++)
            log.LogInformation("line");
        factory.Dispose();

        // Then: the flush gives up, well before the 10 second request timeout
        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(8));
        _problems.ToString().ShouldContain("faster than they can be sent");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("k7mq2x9d4fab")]
    [InlineData("https://qiklog.com/")]
    public void Given_something_that_is_not_a_link_When_configured_Then_it_fails_at_startup(string? link)
    {
        // Given / When / Then
        Should.Throw<ArgumentException>(() => LoggerFactory.Create(logging => logging.AddQikLog(link!)));
    }

    [Fact]
    public void Given_a_link_When_configured_Then_the_provider_is_registered()
    {
        // Given
        var services = new ServiceCollection();

        // When
        services.AddLogging(logging => logging.AddQikLog($" {Link}/ "));

        // Then
        using var provider = services.BuildServiceProvider();
        provider.GetServices<ILoggerProvider>().ShouldHaveSingleItem().ShouldBeOfType<QikLogLoggerProvider>();
    }
}
