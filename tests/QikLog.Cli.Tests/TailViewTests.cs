using QikLog.Cli.Tail;
using QikLog.Core;
using Shouldly;
using Xunit;

namespace QikLog.Cli.Tests;

public sealed class TailViewTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 14, 17, 0, 0, TimeSpan.Zero);
    private static readonly LinkTarget Link = new("vhvjsmgm3wrk", LinkTarget.DefaultApi);

    private static LogEntry Line(string message, int ms, string? trace = null, LogLevel level = LogLevel.Info) =>
        new("link-vhvjsmgm3wrk", level, message, T0.AddMilliseconds(ms),
            trace is null ? null : new Dictionary<string, string> { [CorrelationId.PropertyName] = trace });

    private static TailView ViewWith(params LogEntry[] entries)
    {
        var view = new TailView(Link, Palette.Plain(), t => t);
        view.Apply(new FeedEvent.Status(FeedStatus.Live));
        view.Apply(new FeedEvent.Snapshot(entries));
        return view;
    }

    private static string Screen(TailView view, int width = 100, int height = 20) =>
        string.Join('\n', view.Render(width, height).Lines.Select(l => l.TrimEnd()));

    private static LogEntry[] CartAndCheckout() =>
    [
        Line("Application started", 0),
        Line("Handling GET /api/cart/1", 10, "cart1"),
        Line("Executed DbCommand (31ms) [Parameters=[@__id_0='1']]", 20, "cart1"),
        Line("SELECT c.\"Id\"", 20, "cart1"),
        Line("FROM \"Carts\" AS c", 20, "cart1"),
        Line("GET /api/cart/1 200 74ms", 30, "cart1"),
        Line("Charging card", 40, "pay1"),
        Line("System.NullReferenceException: cart was null", 50, "pay1", LogLevel.Error),
        Line("at Shop.CheckoutService.Pay() in /src/CheckoutService.cs:line 42", 50, "pay1", LogLevel.Error),
        Line("POST /api/checkout 500 143ms", 60, "pay1")
    ];

    [Fact]
    public void Given_lines_with_correlation_ids_When_drawn_Then_each_request_is_one_card_and_failed_ones_start_open()
    {
        // Given: two requests and a line that belongs to none
        var view = ViewWith(CartAndCheckout());

        // When
        var screen = Screen(view);

        // Then: the good request is one closed line, the failed one is open with its stack
        screen.ShouldContain("▸ 17:00:00  GET /api/cart/1  200  74ms");
        screen.ShouldContain("▾ 17:00:00  POST /api/checkout  500  143ms");
        screen.ShouldContain("✖ System.NullReferenceException: cart was null");
        screen.ShouldContain("at Shop.CheckoutService.Pay()");
        screen.ShouldNotContain("Handling GET /api/cart/1");
    }

    [Fact]
    public void Given_a_closed_request_When_enter_is_pressed_Then_it_opens_and_its_sql_folds_to_the_statement()
    {
        // Given: the cart request selected
        var view = ViewWith(CartAndCheckout());
        Screen(view);
        view.Handle(new InputEvent.Key("k"), 100, 20, T0);

        // When
        view.Handle(new InputEvent.Key("enter"), 100, 20, T0);
        var screen = Screen(view);

        // Then: the EF Core command shows its statement and time, the rest folded
        screen.ShouldContain("Handling GET /api/cart/1");
        screen.ShouldContain("sql SELECT c.\"Id\"  31ms  + 1 line");
        screen.ShouldNotContain("Executed DbCommand");
    }

    [Fact]
    public void Given_a_request_When_it_is_double_clicked_Then_the_detail_window_shows_every_line()
    {
        // Given
        var view = ViewWith(CartAndCheckout());
        var lines = view.Render(100, 20).Lines;
        var y = lines.ToList().FindIndex(l => l.Contains("GET /api/cart/1"));

        // When: two clicks on the same row, quickly
        view.Handle(new InputEvent.Mouse(InputEvent.MouseKind.Press, 20, y), 100, 20, T0);
        view.Handle(new InputEvent.Mouse(InputEvent.MouseKind.Press, 20, y), 100, 20, T0.AddMilliseconds(200));
        var screen = Screen(view);

        // Then: a window with the request ID and the full SQL
        screen.ShouldContain("╭─ GET /api/cart/1  200  74ms");
        screen.ShouldContain("cart1 · 3 lines");
        screen.ShouldContain("Executed DbCommand (31ms)");
        screen.ShouldContain("FROM \"Carts\" AS c");
    }

    [Fact]
    public void Given_the_user_scrolled_up_When_a_line_is_pushed_Then_the_view_stays_and_counts_it()
    {
        // Given
        var view = ViewWith(CartAndCheckout());
        Screen(view);
        view.Handle(new InputEvent.Key("k"), 100, 20, T0);

        // When
        view.Apply(new FeedEvent.Pushed(Line("late line", 900)));
        var screen = Screen(view);

        // Then
        view.Following.ShouldBeFalse();
        screen.ShouldContain("↓ 1 new line · G to follow");

        // And G follows again
        view.Handle(new InputEvent.Key("G"), 100, 20, T0);
        view.Following.ShouldBeTrue();
    }

    [Fact]
    public void Given_a_filter_When_a_line_of_a_request_matches_Then_the_whole_request_stays()
    {
        // Given
        var view = ViewWith(CartAndCheckout());

        // When
        view.Handle(new InputEvent.Key("/"), 100, 20, T0);
        foreach (var c in "charging")
            view.Handle(new InputEvent.Key(c.ToString()), 100, 20, T0);
        view.Handle(new InputEvent.Key("up"), 100, 20, T0);
        var screen = Screen(view);

        // Then: named keys are not typed into the filter
        screen.ShouldContain("/ charging");
        screen.ShouldNotContain("chargingup");
        screen.ShouldContain("POST /api/checkout");
        screen.ShouldNotContain("GET /api/cart/1");
        screen.ShouldNotContain("Application started");
    }

    [Fact]
    public void Given_a_line_with_escape_codes_When_drawn_Then_they_cannot_reach_the_terminal()
    {
        // Given: a hostile line that would clear the screen
        var view = new TailView(Link, Palette.Color(false), t => t);
        view.Apply(new FeedEvent.Snapshot([Line("hi \u001b[2J\u001b]52;c;aGk=\u0007 there", 0)]));

        // When
        var lines = view.Render(80, 10).Lines;

        // Then: no ESC or BEL from the log text, only our own colour codes
        var body = string.Join("", lines.Where(l => l.Contains("hi")));
        body.ShouldNotContain("\u001b[2J");
        body.ShouldNotContain("\u001b]52");
        body.ShouldNotContain("\u0007");
    }

    [Fact]
    public void Given_y_on_a_request_When_pressed_Then_it_copies_the_same_text_as_the_web_copy_button()
    {
        // Given: the newest request selected, as when following
        var view = ViewWith(CartAndCheckout());
        Screen(view);

        // When
        var action = view.Handle(new InputEvent.Key("y"), 100, 20, T0);

        // Then
        var copy = action.ShouldBeOfType<ViewAction.Copy>();
        copy.Text.ShouldStartWith("POST /api/checkout · 500 · 143ms · pay1\n");
    }

    [Fact]
    public void Given_an_empty_link_When_drawn_Then_it_says_how_to_send_a_line()
    {
        var view = ViewWith();
        Screen(view).ShouldContain("curl https://qiklog.com/l/vhvjsmgm3wrk -d \"it works\"");
    }
}

public sealed class LinkTargetTests
{
    [Theory]
    [InlineData("vhvjsmgm3wrk", "https://api.qiklog.com")]
    [InlineData(" https://qiklog.com/l/vhvjsmgm3wrk ", "https://api.qiklog.com")]
    [InlineData("https://www.qiklog.com/l/vhvjsmgm3wrk/raw", "https://api.qiklog.com")]
    [InlineData("https://app.qiklog.com/l/vhvjsmgm3wrk", "https://api.qiklog.com")]
    [InlineData("http://localhost:5080/l/vhvjsmgm3wrk", "http://localhost:5080")]
    public void Given_what_people_paste_When_parsed_Then_the_id_and_api_are_found(string input, string api)
    {
        var target = LinkTarget.Parse(input);
        target.ShouldNotBeNull();
        target.Id.ShouldBe("vhvjsmgm3wrk");
        target.Api.ShouldBe(api);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a link")]
    [InlineData("https://qiklog.com/l/short")]
    [InlineData("ftp://qiklog.com/l/vhvjsmgm3wrk")]
    [InlineData("https://qiklog.com/l/vhvjsmgm3wrk/other")]
    public void Given_something_else_When_parsed_Then_null(string input) =>
        LinkTarget.Parse(input).ShouldBeNull();
}

public sealed class InputParserTests
{
    [Fact]
    public void Given_terminal_bytes_When_parsed_Then_keys_and_clicks_come_out()
    {
        var parser = new InputParser();
        var events = parser.Feed("k\u001b[A\r \u001b[<0;10;3M\u001b[<0;10;3m\u001b[<65;1;1M\u001b[6~\u0003\u001b"u8.ToArray());

        events.ShouldBe(
        [
            new InputEvent.Key("k"),
            new InputEvent.Key("up"),
            new InputEvent.Key("enter"),
            new InputEvent.Key(" "),
            new InputEvent.Mouse(InputEvent.MouseKind.Press, 9, 2),
            new InputEvent.Mouse(InputEvent.MouseKind.WheelDown, 0, 0),
            new InputEvent.Key("pgdn"),
            new InputEvent.Key("ctrl+c"),
            new InputEvent.Key("esc")
        ]);
    }
}

public sealed class TailRowsTests
{
    [Fact]
    public void Given_a_pushed_line_When_history_is_read_again_Then_it_is_neither_lost_nor_doubled()
    {
        // Given: one line shown, pushed with more timestamp digits than the store keeps
        var at = new DateTimeOffset(2026, 12, 14, 17, 0, 0, TimeSpan.Zero).AddTicks(1234567);
        var pushed = new LogEntry("s", LogLevel.Info, "same", at);
        long key = 0;
        var shown = new List<TailRow> { new(key++, pushed) };

        // When: history has it (rounded to ms), twice the same text, and one more
        var stored = pushed with { Timestamp = at.AddTicks(-(at.Ticks % TimeSpan.TicksPerMillisecond)) };
        var (rows, added) = TailRows.Reconcile(shown, [stored, stored, new LogEntry("s", LogLevel.Info, "new", at)], () => key++);

        // Then
        rows.Count.ShouldBe(3);
        rows[0].Key.ShouldBe(0);
        added.ShouldBe(2);
    }
}
