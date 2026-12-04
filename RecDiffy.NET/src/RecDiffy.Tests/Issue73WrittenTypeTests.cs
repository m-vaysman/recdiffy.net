using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// Issue 73, stabilization. A rule declares the type it writes. A format version 2 profile that points such a rule at a field of
// another type is refused at compile, with a named error, instead of running and breaking row by row. Format version 1 compiles
// the same profile as it always did. Every profile declares a culture.
public class Issue73WrittenTypeTests
{
    private const string Code = "RuleWritesWrongType";

    private static readonly string[] Columns = ["Id", "Ref", "Src"];

    private static string Target(string type) =>
        type switch
        {
            "Decimal" => Field("Target", "Decimal", "Economic", 2),
            "Date" => Field("Target", "Date", "Economic"),
            _ => Field("Target", type, "Identity"),
        };

    private static string Profile(int version, string call, string type) =>
        Issue73ReadContractTests.Profile(version, Columns, [KeyField, Target(type)], PlaceIn(call));

    // The number and date rules run in the parse phase. The text rules identify.
    private static string PlaceIn(string call) =>
        call.Contains("\"decimal.parse\"", StringComparison.Ordinal) || call.Contains("\"date.parse\"", StringComparison.Ordinal)
            ? Issue73ReadContractTests.SideText([KeyRule], [call], [], [])
            : Issue73ReadContractTests.SideText([KeyRule, call], [], [], []);

    private static string Rule(string rule, string extra = "") =>
        "{ \"rule\": \"" + rule + "\", \"from\": \"Src\", \"to\": \"Target\"" + extra + " }";

    public static TheoryData<string, string, string> Mismatches => new()
    {
        { "decimal.parse", "", "Symbol" },
        { "decimal.parse", "", "Text" },
        { "decimal.parse", "", "Date" },
        { "symbol.map", "", "Decimal" },
        { "symbol.map", "", "Text" },
        { "symbol.map", "", "Date" },
        { "text.copy", "", "Decimal" },
        { "text.copy", "", "Symbol" },
        { "date.parse", ", \"formats\": [ \"yyyy-MM-dd\" ]", "Decimal" },
        { "date.parse", ", \"formats\": [ \"yyyy-MM-dd\" ]", "Text" },
        { "identifier.map", ", \"scheme\": \"ISIN\"", "Symbol" },
    };

    public static TheoryData<string, string, string> Fits => new()
    {
        { "decimal.parse", "", "Decimal" },
        { "symbol.map", "", "Symbol" },
        { "text.copy", "", "Text" },
        { "date.parse", ", \"formats\": [ \"yyyy-MM-dd\" ]", "Date" },
        { "identifier.map", ", \"scheme\": \"ISIN\"", "Identifier" },
        { "text.regex", ", \"pattern\": \"x\", \"replacement\": \"y\"", "Symbol" },
        { "text.regex", ", \"pattern\": \"x\", \"replacement\": \"y\"", "Text" },
    };

    [Theory]
    [MemberData(nameof(Mismatches))]
    public void Version_two_refuses_a_rule_that_writes_a_type_the_field_does_not_have(string rule, string extra, string type)
    {
        var errors = SemanticsGroupCHarness.Refusal(Profile(2, Rule(rule, extra), type));

        var found = errors.Where(error => string.Equals(error.Code, Code, StringComparison.Ordinal)).ToArray();
        Assert.Equal(2, found.Length);
        var error = found[0];
        Assert.Contains("normalization.right.", found[1].Message, StringComparison.Ordinal);
        Assert.Contains(rule, error.Message, StringComparison.Ordinal);
        Assert.Contains("'Target'", error.Message, StringComparison.Ordinal);
        Assert.Contains("normalization.left.", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Fits))]
    public void Version_two_accepts_a_rule_that_writes_the_type_the_field_has(string rule, string extra, string type)
    {
        var compiled = SemanticsGroupCHarness.Compile(Profile(2, Rule(rule, extra), type));

        Assert.NotNull(compiled.Reads);
    }

    [Theory]
    [MemberData(nameof(Mismatches))]
    public void Version_one_compiles_the_same_profile_as_before(string rule, string extra, string type)
    {
        var compiled = SemanticsGroupCHarness.Compile(Profile(1, Rule(rule, extra), type));

        Assert.Null(compiled.Reads);
    }

    [Fact]
    public void The_message_names_the_type_the_rule_writes_and_the_type_the_field_has()
    {
        var error = SemanticsGroupCHarness.Refusal(Profile(2, Rule("decimal.parse"), "Symbol")).First(error => string.Equals(error.Code, Code, StringComparison.Ordinal));

        Assert.Contains("Symbol", error.Message, StringComparison.Ordinal);
        Assert.Contains("Decimal", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_rule_that_writes_a_field_no_one_declared_gets_the_unknown_field_refusal_and_not_this_one()
    {
        var json = Issue73ReadContractTests.Profile(2, Columns, [KeyField], PlaceIn(Rule("decimal.parse")));

        var errors = SemanticsGroupCHarness.Refusal(json);

        Assert.DoesNotContain(errors, error => string.Equals(error.Code, Code, StringComparison.Ordinal));
        Assert.Contains(errors, error => string.Equals(error.Code, "UnknownField", StringComparison.Ordinal));
    }
}
