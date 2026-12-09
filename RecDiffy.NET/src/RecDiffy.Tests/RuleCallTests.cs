using System.Collections.Immutable;

namespace RecDiffy.Tests;

public class RuleCallTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t")]
    public void Null_or_blank_rule_throws(string? rule)
    {
        Assert.Throws<ArgumentNullException>("Rule", () => new RuleCall(
            rule!,
            null,
            ImmutableDictionary<string, string>.Empty,
            ImmutableDictionary<string, IReadOnlyList<string>>.Empty,
            ImmutableDictionary<string, IReadOnlyDictionary<string, string>>.Empty));
    }

    [Fact]
    public void Nonblank_rule_is_preserved()
    {
        var call = new RuleCall(
            "text.trim",
            null,
            ImmutableDictionary<string, string>.Empty,
            ImmutableDictionary<string, IReadOnlyList<string>>.Empty,
            ImmutableDictionary<string, IReadOnlyDictionary<string, string>>.Empty);

        Assert.Equal("text.trim", call.Rule);
    }
}
