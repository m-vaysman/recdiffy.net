using System.Collections.Immutable;

namespace RecDiffy.Tests;

public class RuleCallDictionaryTests
{
    [Fact]
    public void Read_only_interfaces_are_immutable_collections()
    {
        var list = new List<string> { "original" };
        var map = new Dictionary<string, string>(StringComparer.Ordinal) { ["inner"] = "original" };
        var call = new RuleCall(
            "rule",
            new WhenClause("field", null, null, null),
            new Dictionary<string, string>(StringComparer.Ordinal) { ["key"] = "original" },
            new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { ["key"] = list },
            new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal) { ["key"] = map });

        IReadOnlyDictionary<string, string> strings = call.Strings;
        IReadOnlyDictionary<string, IReadOnlyList<string>> lists = call.Lists;
        IReadOnlyList<string> storedList = lists["key"];
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> maps = call.Maps;
        IReadOnlyDictionary<string, string> storedMap = maps["key"];

        Assert.IsType<ImmutableDictionary<string, string>>(strings);
        Assert.IsType<ImmutableDictionary<string, IReadOnlyList<string>>>(lists);
        Assert.IsType<ImmutableArray<string>>(storedList);
        Assert.IsType<ImmutableDictionary<string, IReadOnlyDictionary<string, string>>>(maps);
        Assert.IsType<ImmutableDictionary<string, string>>(storedMap);
    }

    [Fact]
    public void Dictionaries_and_nested_collections_cannot_be_changed()
    {
        var strings = new Dictionary<string, string>(StringComparer.Ordinal) { ["key"] = "original" };
        var list = new List<string> { "original" };
        var lists = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { ["key"] = list };
        var map = new Dictionary<string, string>(StringComparer.Ordinal) { ["inner"] = "original" };
        var maps = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal)
        {
            ["key"] = map,
        };
        var call = new RuleCall("rule", new WhenClause("field", null, null, null), strings, lists, maps);

        strings["key"] = "changed";
        list[0] = "changed";
        lists["key"] = new[] { "changed" };
        map["inner"] = "changed";
        maps["key"] = new Dictionary<string, string>(StringComparer.Ordinal) { ["inner"] = "changed" };

        Assert.Equal("original", call.Strings["key"]);
        Assert.Equal("original", Assert.Single(call.Lists["key"]));
        Assert.Equal("original", call.Maps["key"]["inner"]);
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, string>)call.Strings).Add("other", "value"));
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, IReadOnlyList<string>>)call.Lists).Add("other", Array.Empty<string>()));
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, IReadOnlyDictionary<string, string>>)call.Maps).Add("other", new Dictionary<string, string>(StringComparer.Ordinal)));
        Assert.Throws<NotSupportedException>(() => ((IList<string>)call.Lists["key"]).Add("other"));
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, string>)call.Maps["key"]).Add("other", "value"));
    }

    [Fact]
    public void Null_dictionaries_throw_with_their_parameter_name()
    {
        var when = new WhenClause("field", null, null, null);
        var strings = new Dictionary<string, string>(StringComparer.Ordinal);
        var lists = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        var maps = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);

        Assert.Throws<ArgumentNullException>("Strings", () => new RuleCall("rule", when, null!, lists, maps));
        Assert.Throws<ArgumentNullException>("Lists", () => new RuleCall("rule", when, strings, null!, maps));
        Assert.Throws<ArgumentNullException>("Maps", () => new RuleCall("rule", when, strings, lists, null!));
    }
}
