using QikLog.Web.Demo;
using Shouldly;
using Xunit;

namespace QikLog.Web.Tests;

public sealed class CodeHighlighterTests
{
    [Fact]
    public void Given_curl_sample_When_highlighting_Then_command_flags_url_strings_and_json_are_wrapped()
    {
        // Given: the playground's curl sample
        var code = DemoCodeSamples.Render(DemoCodeTab.Curl, "demo", "info", "hi");

        // When: it is highlighted
        var html = CodeHighlighter.Highlight(code, CodeLanguage.Curl);

        // Then: each kind of token has its class
        html.ShouldStartWith("<span class=\"tok-cmd\">curl</span>");
        html.ShouldContain("<span class=\"tok-flag\">-X</span>");
        html.ShouldContain("<span class=\"tok-url\">https://api.qiklog.com/v1/logs</span>");
        html.ShouldContain("<span class=\"tok-str\">&quot;Authorization: Bearer $QIKLOG_API_KEY&quot;</span>");
        html.ShouldContain("<span class=\"tok-key\">&quot;message&quot;</span>");
        html.ShouldContain("<span class=\"tok-str\">&quot;hi&quot;</span>");
    }

    [Fact]
    public void Given_csharp_and_js_samples_When_highlighting_Then_keywords_types_and_keys_are_wrapped()
    {
        // Given / When: both samples are highlighted
        var cs = CodeHighlighter.Highlight(DemoCodeSamples.CSharpTemplate, CodeLanguage.CSharp);
        var js = CodeHighlighter.Highlight(DemoCodeSamples.JavaScriptTemplate, CodeLanguage.JavaScript);

        // Then: keywords, types and object keys are marked
        cs.ShouldContain("<span class=\"tok-kw\">using</span>");
        cs.ShouldContain("<span class=\"tok-type\">HttpClient</span>");
        cs.ShouldContain("<span class=\"tok-key\">source</span>");
        js.ShouldContain("<span class=\"tok-kw\">await</span>");
        js.ShouldContain("<span class=\"tok-cmd\">fetch</span>");
        js.ShouldContain("<span class=\"tok-key\">method</span>");
    }

    [Fact]
    public void Given_markup_in_visitor_text_When_highlighting_Then_it_is_encoded_not_rendered()
    {
        // Given: a message carrying markup
        var code = DemoCodeSamples.Render(DemoCodeTab.JavaScript, "demo", "info", "<img src=x onerror=alert(1)>");

        // When: it is highlighted
        var html = CodeHighlighter.Highlight(code, CodeLanguage.JavaScript);

        // Then: no raw tag survives
        html.ShouldNotContain("<img");
        html.ShouldContain("&lt;img");
    }

    [Fact]
    public void Given_any_sample_When_highlighting_Then_text_content_is_unchanged()
    {
        // Given: every tab's rendered sample
        foreach (var tab in Enum.GetValues<DemoCodeTab>())
        {
            var code = DemoCodeSamples.Render(tab, "demo", "info", "a \"quoted\" & <odd> line");

            // When: it is highlighted and the tags are stripped
            var html = CodeHighlighter.Highlight(code, CodeHighlighter.For(tab));
            var text = System.Net.WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Replace(html, "<[^>]+>", ""));

            // Then: the visitor sees exactly the original code
            text.ShouldBe(code);
        }
    }
}
