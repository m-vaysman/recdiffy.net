using RecDiffy.Results;
using static RecDiffy.Tests.Issue73ReadContractTests;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// Issue 73, routes. In a profile of format version 2 a route takes a row whose field holds the operand, and a route that names
// the empty text takes only a row whose field is a blank the source states. A field that was never written, or whose rule had
// an unknown condition, is unknown: the row is on no route and shows as left only or right only. A route names a declared
// field and nothing else. Every profile declares a culture, and every table is the text of a file.
public class Issue73RouteTests
{
    private static readonly string[] Columns = ["Id", "Ref", "Kind", "Qty", "Amt"];

    private const string Header = "Id,Ref,Kind,Qty,Amt";

    private static readonly string[] Fields =
    [
        KeyField,
        "{ \"name\": \"AssetClass\", \"type\": \"Symbol\", \"role\": \"Identity\" }",
        "{ \"name\": \"Flag\", \"type\": \"Symbol\", \"role\": \"Identity\" }",
        Field("Quantity", "Decimal", "Economic", 2),
        Field("Amount", "Decimal", "Economic", 2),
    ];

    private static string Rules(string kindRules) => SideText([KeyRule, kindRules], [Number("Qty", "Quantity"), Number("Amt", "Amount")], [], []);

    private static string Path(string id, string passId, string route, string diffFields) =>
        "{ \"id\": \"" + id + "\", \"route\": " + route + ", \"passes\": [ { \"id\": \"" + passId + "\", \"pass\": \"match.naturalKey\", \"key\": [ \"TradeId\" ] } ], \"diff\": { \"fields\": { " + diffFields + " } } }";

    private static string RouteOn(string field, string operand) => "{ \"rule\": \"route.byField\", \"field\": \"" + field + "\", \"equals\": " + operand + " }";

    private static string Bond(string field = "AssetClass") => Path("bond", "P1", RouteOn(field, "\"Bond\""), "");

    // The blank path compares Amount only for a row whose quantity is 999, so a row that reaches it with Quantity 5 does not compare Amount.
    // Format version 2 writes the number unquoted. Format version 1 reads text only.
    private static string Blank(int version = 2) =>
        Path("blank", "P2", RouteOn("AssetClass", "\"\""), "\"Amount\": { \"applicableWhen\": { \"field\": \"Quantity\", \"equals\": " + (version is 2 ? "999" : "\"999\"") + " } }");

    private static string Plain => Call("symbol.map", "\"from\": \"Kind\", \"to\": \"AssetClass\"");

    // The kind is mapped only when the row says OTHER, which no row here does: the field is never written.
    private static string NeverWritten => Call("symbol.map", "\"from\": \"Kind\", \"to\": \"AssetClass\"", Equal("Ref", "OTHER"));

    private static string FlagNeverWritten => Call("symbol.map", "\"from\": \"Kind\", \"to\": \"Flag\"", Equal("Ref", "OTHER"));

    // The kind is mapped only when Flag says Y, and Flag was never written, so the condition is unknown and the field holds an unknown.
    private static string UnknownCondition => Call("symbol.map", "\"from\": \"Kind\", \"to\": \"AssetClass\"", Equal("Flag", "Y"));

    private static IReconciliationResult RunTwoPaths(int version, string kindRules, string kind) =>
        Run(
            Profile(version, Columns, Columns, Fields, Rules(kindRules), Rules(kindRules), Bond() + ", " + Blank(version)),
            Header + "\nL1,T1," + kind + ",5,10.00",
            Header + "\nR1,T1," + kind + ",5,99.00");

    private static string Both(string first, string second) => first + ", " + second;

    private static string[] Alignments(IReconciliationResult result) =>
        [.. result.Entries.Select(entry => entry.Alignment.ToString()).OrderBy(name => name, StringComparer.Ordinal)];

    [Fact]
    public void A_row_on_the_route_that_names_its_value_is_compared()
    {
        var entry = Assert.Single(RunTwoPaths(2, Plain, "Bond").Entries);

        Assert.Equal(Alignment.Matched, entry.Alignment);
        Assert.Equal(FieldOutcome.Break, entry.Outcome);
    }

    [Fact]
    public void A_blank_the_source_states_is_taken_by_the_route_that_names_the_empty_text()
    {
        var entry = Assert.Single(RunTwoPaths(2, Plain, "").Entries);

        Assert.Equal(Alignment.Matched, entry.Alignment);
        Assert.Equal(FieldOutcome.Exact, entry.Outcome);
        Assert.Empty(entry.Diffs);
    }

    [Fact]
    public void A_field_no_rule_wrote_is_on_no_route_even_when_the_source_says_Bond()
    {
        var result = RunTwoPaths(2, NeverWritten, "Bond");

        Assert.Equal(["LeftOnly", "RightOnly"], Alignments(result));
        Assert.DoesNotContain(result.Entries, entry => entry.Outcome is FieldOutcome.Exact);
    }

    [Fact]
    public void A_field_whose_rule_had_an_unknown_condition_is_on_no_route_even_when_the_source_says_Bond()
    {
        var result = RunTwoPaths(2, Both(FlagNeverWritten, UnknownCondition), "Bond");

        Assert.Equal(["LeftOnly", "RightOnly"], Alignments(result));
        Assert.DoesNotContain(result.Entries, entry => entry.Outcome is FieldOutcome.Exact);
    }

    [Fact]
    public void A_field_with_an_unknown_value_is_on_no_route_when_only_one_path_names_a_value()
    {
        var result = Run(
            Profile(2, Columns, Columns, Fields, Rules(Both(FlagNeverWritten, UnknownCondition)), Rules(Both(FlagNeverWritten, UnknownCondition)), Bond()),
            Header + "\nL1,T1,Bond,5,10.00",
            Header + "\nR1,T1,Bond,5,99.00");

        Assert.Equal(["LeftOnly", "RightOnly"], Alignments(result));
    }

    [Fact]
    public void A_field_with_an_unknown_value_is_on_no_route_when_the_only_path_names_the_empty_text()
    {
        var result = Run(
            Profile(2, Columns, Columns, Fields, Rules(Both(FlagNeverWritten, UnknownCondition)), Rules(Both(FlagNeverWritten, UnknownCondition)), Blank()),
            Header + "\nL1,T1,Bond,5,10.00",
            Header + "\nR1,T1,Bond,5,99.00");

        Assert.Equal(["LeftOnly", "RightOnly"], Alignments(result));
    }

    [Fact]
    public void A_route_that_names_the_empty_text_takes_a_decimal_field_the_source_leaves_blank_and_not_one_that_was_never_written()
    {
        var blankQuantity = Path("blank", "P2", RouteOn("Quantity", "\"\""), "");
        var neverQuantity = Call("decimal.parse", "\"from\": \"Qty\", \"to\": \"Quantity\"", Equal("Ref", "OTHER"));
        string SideOf(string quantityRule) => SideText([KeyRule, Plain], [quantityRule, Number("Amt", "Amount")], [], []);

        var stated = Run(
            Profile(2, Columns, Columns, Fields, SideOf(Number("Qty", "Quantity")), SideOf(Number("Qty", "Quantity")), blankQuantity),
            Header + "\nL1,T1,Bond,,10.00",
            Header + "\nR1,T1,Bond,,99.00");
        var unknown = Run(
            Profile(2, Columns, Columns, Fields, SideOf(neverQuantity), SideOf(neverQuantity), blankQuantity),
            Header + "\nL1,T1,Bond,5,10.00",
            Header + "\nR1,T1,Bond,5,99.00");

        Assert.Equal(["Matched"], Alignments(stated));
        Assert.Equal(["LeftOnly", "RightOnly"], Alignments(unknown));
    }

    [Fact]
    public void A_profile_of_format_version_1_still_routes_a_field_no_rule_wrote_as_the_empty_text()
    {
        var result = RunTwoPaths(1, NeverWritten, "Bond");

        var entry = Assert.Single(result.Entries);
        Assert.Equal(Alignment.Matched, entry.Alignment);
        Assert.Equal(FieldOutcome.Exact, entry.Outcome);
    }

    // A route names a declared field. A name that is only a source column is refused, once, as it is at base, and the
    // compiled read contract does not resolve it to a column behind the refusal.
    [Theory]
    [InlineData("\"Bond\"")]
    [InlineData("100")]
    [InlineData("\"\"")]
    public void A_route_on_a_name_that_is_only_a_source_column_is_refused_once_whatever_its_operand(string operand)
    {
        var json = Profile(2, Columns, Columns, Fields, Rules(Plain), Rules(Plain), Path("kind", "P1", RouteOn("Kind", operand), ""));

        var error = Assert.Single(SemanticsGroupCHarness.Refusal(json));

        Assert.Equal("UnknownField", error.Code);
        Assert.Contains("Kind", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_route_on_a_name_that_is_a_declared_field_and_also_a_listed_column_reads_the_field()
    {
        string[] columns = [.. Columns, "AssetClass"];
        var json = Profile(2, columns, columns, Fields, Rules(Plain), Rules(Plain), Bond());

        var route = Assert.IsType<ResolvedRead>(SemanticsGroupCHarness.Compile(json).Reads!.Paths[0].Route);

        Assert.Equal((ReadSource.Field, "AssetClass"), (route.Source, route.Name));
    }
}
