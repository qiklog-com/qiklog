using QikLog.Core;
using QikLog.Core.Tail;
using QikLog.Web.Tail;
using Shouldly;
using Xunit;
using LogLevel = QikLog.Core.LogLevel;

namespace QikLog.Web.Tests;

public sealed class TailGroupingTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 14, 19, 28, 40, 500, TimeSpan.Zero);

    private static LogEntry Line(string message, int ms, LogLevel level = LogLevel.Info, string? trace = null) =>
        new("s", level, message, T0.AddMilliseconds(ms),
            trace is null ? null : new Dictionary<string, string> { ["CorrelationId"] = trace });

    private static readonly LogEntry[] Cart =
    [
        Line("Loading cart 1", 9),
        Line("Executed DbCommand (31ms) [Parameters=[@id='?' (DbType = Int32)]]\nSELECT \"c\".\"Id\" FROM \"Carts\" AS \"c\"", 52),
        Line("Cart 1 has 1 items, total 25.0", 62),
        Line("GET /api/cart/1 200 74ms", 86)
    ];

    [Fact]
    public void Given_lines_from_two_requests_and_one_without_an_id_When_grouping_Then_each_request_is_one_group_where_it_started()
    {
        // Given: A, B, (none), A
        var rows = new[] { ("a1", "A"), ("b1", "B"), ("x", (string?)null), ("a2", "A") };

        // When
        var items = TailGrouping.Build(rows, r => r.Item2);

        // Then: A (with both lines), B, then the single line
        items.Count.ShouldBe(3);
        var a = items[0].ShouldBeOfType<TailItem<(string, string?)>.Group>();
        a.Trace.ShouldBe("A");
        a.Rows.Select(r => r.Item1).ShouldBe(["a1", "a2"]);
        items[1].ShouldBeOfType<TailItem<(string, string?)>.Group>().Trace.ShouldBe("B");
        items[2].ShouldBeOfType<TailItem<(string, string?)>.Single>().Row.Item1.ShouldBe("x");
    }

    [Theory]
    [InlineData("GET /api/cart/1 200 74ms", LineLane.Browser)]
    [InlineData("POST /api/cart/1/items failed 12ms", LineLane.Browser)]
    [InlineData("Executed DbCommand (0ms) [Parameters=[]]\nSELECT 1", LineLane.Sql)]
    [InlineData("Failed executing DbCommand (12ms) [Parameters=[]]", LineLane.Sql)]
    [InlineData("SELECT * FROM carts", LineLane.Sql)]
    [InlineData("Loading cart 1", LineLane.Server)]
    [InlineData("GET /api/cart/1 took a while", LineLane.Server)]
    public void Given_a_message_When_reading_its_lane_Then_browser_sql_and_server_are_told_apart(string message, LineLane lane)
    {
        // Given / When / Then
        TailGrouping.LaneOf(Line(message, 0)).ShouldBe(lane);
    }

    [Fact]
    public void Given_a_serilog_ef_core_context_When_reading_the_lane_Then_it_is_sql()
    {
        // Given: Serilog's SourceContext from EF Core, with a message that does not look like SQL
        var entry = new LogEntry("s", LogLevel.Info, "Executing command", T0,
            new Dictionary<string, string> { ["SourceContext"] = "Microsoft.EntityFrameworkCore.Database.Command" });

        // When / Then
        TailGrouping.LaneOf(entry).ShouldBe(LineLane.Sql);
    }

    [Fact]
    public void Given_a_request_with_a_browser_line_When_reading_its_header_Then_method_path_status_and_duration_come_from_it()
    {
        // Given / When
        var header = TailGrouping.HeaderOf(Cart);

        // Then
        header.ShouldBe(new RequestHeader("GET /api/cart/1", "200", 74));
        TailGrouping.Failed(Cart, header).ShouldBeFalse();
    }

    [Fact]
    public void Given_a_request_without_a_browser_line_When_reading_its_header_Then_the_first_line_is_the_title()
    {
        // Given
        LogEntry[] lines = [Line("Adding SKU-404\nmore", 0), Line("done", 3)];

        // When
        var header = TailGrouping.HeaderOf(lines);

        // Then
        header.ShouldBe(new RequestHeader("Adding SKU-404", null, null));
    }

    [Theory]
    [InlineData("POST /api/cart 500 212ms", LogLevel.Info, true)]
    [InlineData("POST /api/cart failed 3ms", LogLevel.Info, true)]
    [InlineData("POST /api/cart 404 3ms", LogLevel.Warning, false)]
    [InlineData("POST /api/cart 200 3ms", LogLevel.Error, true)]
    public void Given_a_status_and_levels_When_checking_failure_Then_5xx_failures_and_errors_fail(string browser, LogLevel level, bool failed)
    {
        // Given
        LogEntry[] lines = [Line("working", 0, level), Line(browser, 5)];

        // When / Then
        TailGrouping.Failed(lines, TailGrouping.HeaderOf(lines)).ShouldBe(failed);
    }

    [Fact]
    public void Given_a_sql_line_that_took_31ms_When_placing_its_bar_Then_it_ends_when_it_was_logged()
    {
        // Given: the cart request spans from its first line (9ms) to its last (86ms)
        var (start, end) = TailGrouping.Span(Cart);
        (end - start).TotalMilliseconds.ShouldBe(77);

        // When: the SQL line was logged at 52ms after taking 31ms, so it ran 21..52
        var (left, width) = TailGrouping.Bar(Cart[1], start, end);

        // Then: starts 12ms in (15.6%), 31ms long (40.3%)
        left.ShouldBe(15.6);
        width.ShouldBe(40.3);
    }

    [Fact]
    public void Given_a_line_without_a_duration_When_placing_its_bar_Then_it_is_a_tick_at_its_time()
    {
        // Given
        var (start, end) = TailGrouping.Span(Cart);

        // When
        var (left, width) = TailGrouping.Bar(Cart[2], start, end);

        // Then: 62 - 9 = 53ms into a 77ms span
        left.ShouldBe(68.8);
        width.ShouldBe(0);
    }

    [Fact]
    public void Given_a_request_When_copying_Then_the_text_has_a_header_and_every_line_in_full()
    {
        // Given / When
        var text = TailGrouping.CopyText("01J9X9AE4", Cart, t => t.ToString("HH:mm:ss.fff"));

        // Then
        var lines = text.Split('\n');
        lines[0].ShouldBe("GET /api/cart/1 · 200 · 74ms · 01J9X9AE4");
        lines[1].ShouldBe("19:28:40.509 INFO  server  Loading cart 1");
        text.ShouldContain("INFO  sql     Executed DbCommand (31ms)");
        text.ShouldContain("SELECT \"c\".\"Id\" FROM \"Carts\" AS \"c\"");
        text.ShouldEndWith("INFO  browser GET /api/cart/1 200 74ms");
    }

    [Fact]
    public void Given_the_same_id_When_picking_a_chip_color_Then_it_is_stable_and_in_range()
    {
        // Given / When
        var color = TailGrouping.ChipColor("01M9RZ76Y4N1MVQ29AN89X9AE4");

        // Then
        color.ShouldBe(TailGrouping.ChipColor("01M9RZ76Y4N1MVQ29AN89X9AE4"));
        color.ShouldBeInRange(0, 5);
        Enumerable.Range(0, 50).Select(n => TailGrouping.ChipColor($"ID{n}")).Distinct().Count().ShouldBeGreaterThan(3);
    }
}
