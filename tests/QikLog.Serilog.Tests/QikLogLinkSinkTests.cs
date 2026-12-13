using System.Net;
using System.Text.Json;
using Serilog;
using Serilog.Context;
using Shouldly;
using Xunit;

namespace QikLog.Serilog.Tests;

/// <summary>Scenarios from docs/specs/browser-trace.md for <c>WriteTo.QikLog(link)</c>.</summary>
public sealed class QikLogLinkSinkTests
{
    private const string Link = "https://qiklog.com/l/k7mq2x9d4fab";

    [Fact]
    public void Given_only_a_link_When_a_request_logs_Then_lines_go_to_it_with_level_and_correlation()
    {
        // Given
        var handler = new RecordingHandler();

        // When: what the documented middleware does around a request
        using (var log = CreateLogger(handler))
        using (LogContext.PushProperty("CorrelationId", "01ARYZ6S41TSV4RRFFQ69G5FAV"))
        {
            log.Warning("Executed DbCommand ({Elapsed}ms)\n{Sql}", "3", "SELECT \"Id\"\nFROM carts");
            log.Error(new InvalidOperationException("cart was null"), "checkout failed");
        }

        // Then: multi-line SQL is one line, and no credential is sent
        handler.Requests.Select(r => r.Uri!.AbsoluteUri).ShouldBe(
        [
            $"{Link}?level=warn&correlation=01ARYZ6S41TSV4RRFFQ69G5FAV",
            $"{Link}?level=error&correlation=01ARYZ6S41TSV4RRFFQ69G5FAV"
        ]);
        handler.Requests.ShouldAllBe(r => r.AuthScheme == null);
        Message(handler.Requests[0]).ShouldBe("Executed DbCommand (3ms)\nSELECT \"Id\"\nFROM carts");
        Message(handler.Requests[1]).ShouldBe("checkout failed\nInvalidOperationException: cart was null");
    }

    [Fact]
    public void Given_a_line_over_the_limit_or_outside_a_request_When_sent_Then_it_is_shortened_and_has_no_id()
    {
        // Given
        var handler = new RecordingHandler();

        // When
        using (var log = CreateLogger(handler))
            log.Information(new string('x', 5000));

        // Then
        var request = handler.Requests.ShouldHaveSingleItem();
        request.Uri!.Query.ShouldBe("?level=info");
        Message(request).Length.ShouldBe(QikLogLinkSink.MaxLineLength);
        Message(request).ShouldEndWith("x...");
    }

    [Theory]
    [InlineData(HttpStatusCode.PaymentRequired)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.Gone)]
    public void Given_a_finished_link_When_logging_Then_it_sends_once_and_stops_without_throwing(HttpStatusCode status)
    {
        // Given
        var handler = new RecordingHandler { Status = status };

        // When
        using (var log = CreateLogger(handler))
        {
            log.Information("one");
            log.Information("two");
        }

        // Then
        handler.Requests.ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData("")]
    [InlineData("k7mq2x9d4fab")]
    [InlineData("https://qiklog.com/")]
    public void Given_something_that_is_not_a_link_When_configured_Then_it_fails_at_startup(string link)
    {
        // Given / When / Then
        Should.Throw<ArgumentException>(() => new LoggerConfiguration().WriteTo.QikLog(link));
    }

    private static global::Serilog.Core.Logger CreateLogger(RecordingHandler handler) =>
        new LoggerConfiguration()
            .Enrich.FromLogContext()
            .WriteTo.QikLog(Link, handler)
            .CreateLogger();

    private static string Message(RecordedRequest request) =>
        JsonDocument.Parse(request.Body).RootElement.GetProperty("message").GetString()!;
}
