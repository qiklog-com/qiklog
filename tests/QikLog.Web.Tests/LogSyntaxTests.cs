using QikLog.Web.Tail;
using Shouldly;
using Xunit;

namespace QikLog.Web.Tests;

public sealed class LogSyntaxTests
{
    [Fact]
    public void Given_an_ef_core_command_When_highlighting_Then_keywords_names_parameters_and_numbers_are_wrapped()
    {
        // Given
        const string sql = "SELECT \"c\".\"Id\" FROM \"Carts\" AS \"c\" WHERE \"c\".\"Id\" = @id LIMIT 2";

        // When
        var html = LogSyntax.Highlight(sql);

        // Then
        LogSyntax.KindOf(sql).ShouldBe(LogTextKind.Sql);
        html.ShouldStartWith("<span class=\"tok-kw\">SELECT</span>");
        html.ShouldContain("<span class=\"tok-key\">&quot;Carts&quot;</span>");
        html.ShouldContain("<span class=\"tok-kw\">WHERE</span>");
        html.ShouldContain("<span class=\"tok-var\">@id</span>");
        html.ShouldContain("<span class=\"tok-num\">2</span>");
    }

    [Fact]
    public void Given_ef_cores_parameter_list_When_highlighting_Then_it_is_not_read_as_a_bracketed_name()
    {
        // Given
        const string line = "Executed DbCommand (0ms) [Parameters=[@id='?' (DbType = Int32)], CommandTimeout='30']";

        // When
        var html = LogSyntax.Highlight(line);

        // Then: the list's brackets stay plain, and the values inside are still marked
        html.ShouldContain("[Parameters<span class=\"tok-punct\">=</span>[<span class=\"tok-var\">@id</span>");
        html.ShouldContain("<span class=\"tok-str\">&#39;30&#39;</span>");
    }

    [Fact]
    public void Given_a_stack_trace_When_highlighting_Then_the_type_frames_files_and_lines_are_wrapped()
    {
        // Given
        const string trace = """
            DbUpdateException: An error occurred while saving the entity changes.
             ---> SqliteException: SQLite Error 19: 'FOREIGN KEY constraint failed'.
               at Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync(CancellationToken ct)
               at TraceDemo.CartEndpoints.AddItem(Int32 id) in /src/Program.cs:line 58
            """;

        // When
        var html = LogSyntax.Highlight(trace);

        // Then
        LogSyntax.KindOf(trace).ShouldBe(LogTextKind.StackTrace);
        html.ShouldStartWith("<span class=\"tok-type\">DbUpdateException</span>: An error occurred");
        html.ShouldContain(" ---&gt; <span class=\"tok-type\">SqliteException</span>");
        html.ShouldContain("<span class=\"tok-kw\">at</span> <span class=\"tok-type\">Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync(CancellationToken ct)</span>");
        html.ShouldContain("<span class=\"tok-url\">/src/Program.cs</span><span class=\"tok-punct\">:line</span> <span class=\"tok-num\">58</span>");
    }

    [Theory]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("SELECT '<img src=x onerror=alert(1)>' FROM \"<b>\"")]
    [InlineData("boom\n   at <svg onload=alert(1)> in <x>:line 1")]
    [InlineData("SELECT 1 -- <script>")]
    public void Given_markup_in_a_log_line_When_highlighting_Then_it_is_encoded(string message)
    {
        // Given: a line anyone with the link could have sent

        // When
        var html = LogSyntax.Highlight(message);

        // Then: no raw tag of the sender's survives; only our spans do
        html.Replace("<span class=\"tok-", "").Replace("</span>", "").ShouldNotContain("<");
    }

    [Fact]
    public void Given_plain_text_When_highlighting_Then_it_is_only_encoded()
    {
        // Given / When / Then
        LogSyntax.Highlight("Cart 1 has 1 items & a <b>").ShouldBe("Cart 1 has 1 items &amp; a &lt;b&gt;");
    }
}
