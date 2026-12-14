using QikLog.Core;
using Shouldly;
using Xunit;

namespace QikLog.Core.Tests;

public sealed class CorrelationIdTests
{
    [Theory]
    [InlineData("01ARYZ6S41TSV4RRFFQ69G5FAV", "01ARYZ6S41TSV4RRFFQ69G5FAV")]
    [InlineData(" 4bf92f3577b34da6a3ce929d0e0e4736 ", "4bf92f3577b34da6a3ce929d0e0e4736")]
    [InlineData("order-42_a.b", "order-42_a.b")]
    [InlineData("0HN8F4T2R5G1K:00000001", "0HN8F4T2R5G1K:00000001")]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("two words", null)]
    [InlineData("a\nERROR forged", null)]
    [InlineData("<b>", null)]
    public void Given_a_value_When_normalized_Then_only_plain_ids_pass(string? value, string? expected)
    {
        // Given / When / Then
        CorrelationId.Normalize(value).ShouldBe(expected);
    }

    [Fact]
    public void Given_the_length_limit_When_passed_Then_the_id_is_refused()
    {
        // Given / When / Then
        CorrelationId.Normalize(new string('a', 64)).ShouldNotBeNull();
        CorrelationId.Normalize(new string('a', 65)).ShouldBeNull();
    }

    [Theory]
    [InlineData("CorrelationId")]
    [InlineData("correlationId")]
    public void Given_a_line_with_the_property_When_read_Then_case_does_not_matter(string name)
    {
        // Given
        var entry = new LogEntry("s", LogLevel.Info, "m", DateTimeOffset.UnixEpoch, new Dictionary<string, string> { [name] = "abc" });

        // When / Then
        CorrelationId.Of(entry).ShouldBe("abc");
        CorrelationId.Of(entry with { Properties = null }).ShouldBeNull();
    }
}
