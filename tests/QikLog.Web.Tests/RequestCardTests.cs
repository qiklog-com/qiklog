using Bunit;
using QikLog.Core;
using QikLog.Web.Components.Shared;
using Shouldly;
using Xunit;
using LogLevel = QikLog.Core.LogLevel;

namespace QikLog.Web.Tests;

public sealed class RequestCardTests : TestContext
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 14, 19, 28, 44, 100, TimeSpan.Zero);

    private static (long, LogEntry) Line(long key, string message, int ms, LogLevel level = LogLevel.Info) =>
        (key, new LogEntry("s", level, message, T0.AddMilliseconds(ms)));

    private static readonly IReadOnlyList<(long, LogEntry)> Failed =
    [
        Line(1, "Adding SKU-404 to cart 1", 8),
        Line(2, "Failed executing DbCommand (12ms) [Parameters=[@p0='?']]\nINSERT INTO \"CartItems\" (\"Sku\") VALUES (@p0)", 31, LogLevel.Error),
        Line(3, "Saving failed\nDbUpdateException: FOREIGN KEY constraint failed\n   at Cart.Add() in Program.cs:line 58", 204, LogLevel.Error),
        Line(4, "POST /api/cart/1/items 500 212ms", 221, LogLevel.Error)
    ];

    private IRenderedComponent<RequestCard> Render(bool open, bool chip = true) =>
        RenderComponent<RequestCard>(p => p
            .Add(c => c.Trace, "01M9RZ76Y4N1MVQ29ANK4T7Q2")
            .Add(c => c.Lines, Failed)
            .Add(c => c.Open, open)
            .Add(c => c.ShowChip, chip)
            .Add(c => c.Time, t => t.ToString("HH:mm:ss.fff"))
            .Add(c => c.LevelLabel, l => l.ToString().ToUpperInvariant())
            .Add(c => c.LevelStyle, _ => ""));

    [Fact]
    public void Given_a_failed_request_When_the_card_renders_closed_Then_the_header_sums_it_up_in_red()
    {
        // Given / When
        var cut = Render(open: false);

        // Then: method, path, status, duration and counts; the card is marked failed
        cut.Find(".ql-req").GetAttribute("data-failed").ShouldBe("true");
        cut.Find(".ql-req-title").TextContent.ShouldBe("POST /api/cart/1/items");
        cut.Find(".ql-req-status").TextContent.ShouldBe("500");
        cut.Find(".ql-req-dur").TextContent.ShouldBe("212ms");
        cut.Find(".ql-req-summary").TextContent.ShouldBe("4 lines · 3 errors");
        cut.Find(".ql-req-chip").TextContent.ShouldBe("NK4T7Q2"[^6..]);
        cut.FindAll(".ql-req-line").ShouldBeEmpty();
        cut.Find(".ql-req-toggle").GetAttribute("aria-expanded").ShouldBe("false");
    }

    [Fact]
    public void Given_an_open_card_When_it_renders_Then_lanes_and_levels_are_icons_named_in_a_tooltip()
    {
        // Given / When
        var cut = Render(open: true);

        // Then: each lane and level is an icon, with its name on hover and for screen readers
        var sql = cut.FindAll(".ql-lane")[1];
        sql.QuerySelector("svg.ql-ti").ShouldNotBeNull();
        sql.GetAttribute("title").ShouldBe("sql");
        var error = cut.FindAll(".ql-tail-level")[1];
        error.QuerySelector("svg.ql-ti").ShouldNotBeNull();
        error.GetAttribute("data-level").ShouldBe("error");
        error.GetAttribute("title").ShouldBe("ERROR");
        error.QuerySelector(".ql-sr")!.TextContent.ShouldBe("ERROR");
    }

    [Fact]
    public void Given_an_open_card_When_it_renders_Then_lines_have_lanes_offsets_bars_and_folded_details()
    {
        // Given / When
        var cut = Render(open: true);

        // Then: lanes from the text
        cut.FindAll(".ql-lane").Select(l => l.TextContent).ShouldBe(["server", "sql", "server", "browser"]);
        cut.FindAll(".ql-req-off")[0].TextContent.ShouldBe("+0ms");
        cut.FindAll(".ql-req-bar-fill").Count.ShouldBe(4);

        // Then: errors start open, with SQL and the stack trace highlighted
        var details = cut.FindAll(".ql-tail-detail");
        details.Count.ShouldBe(2);
        details[0].InnerHtml.ShouldContain("<span class=\"tok-kw\">INSERT</span>");
        details[1].InnerHtml.ShouldContain("<span class=\"tok-type\">DbUpdateException</span>");
    }

    [Fact]
    public void Given_a_card_When_its_copy_button_renders_Then_it_carries_the_whole_request_as_text()
    {
        // Given / When
        var cut = Render(open: false);

        // Then
        var copy = cut.Find(".ql-req-copy");
        copy.GetAttribute("onclick").ShouldBe("qiklogCopy(this)");
        copy.TextContent.Trim().ShouldBeEmpty();
        copy.QuerySelector("svg.ql-icon-copy").ShouldNotBeNull();
        copy.GetAttribute("aria-label").ShouldBe("Copy request 01M9RZ76Y4N1MVQ29ANK4T7Q2");
        var text = copy.GetAttribute("data-copy")!;
        text.ShouldStartWith("POST /api/cart/1/items · 500 · 212ms · 01M9RZ76Y4N1MVQ29ANK4T7Q2\n");
        text.ShouldContain("DbUpdateException: FOREIGN KEY constraint failed\n   at Cart.Add() in Program.cs:line 58");
        text.ShouldContain("INSERT INTO \"CartItems\"");
    }

    [Fact]
    public void Given_a_filtered_view_When_the_card_renders_Then_it_has_no_chip()
    {
        // Given / When
        var cut = Render(open: true, chip: false);

        // Then
        cut.FindAll(".ql-req-chip").ShouldBeEmpty();
    }
}
