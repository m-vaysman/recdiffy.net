using static RecDiffy.Tests.Issue73ReadContractTests;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// Issue 73, the public plan. In a profile of format version 2 the fields a rule is said to read are the fields it reads whatever
// its arguments say and the fields its arguments resolve to, so the plan never leaves out a field that an argument names. Format
// version 1 keeps the list it always had.
public class Issue73PlanReadsFieldsTests
{
    private static readonly string[] Fields =
    [
        KeyField,
        Field("Signed", "Decimal", "Economic", 0),
        Field("Quantity", "Decimal", "Identity", 0),
        Field("NetCash", "Decimal", "Economic", 2),
        Field("Persp", "Symbol", "Identity"),
        Field("Code", "Symbol", "Identity"),
        Field("AssetClass", "Symbol", "Identity"),
        Field("Side", "Symbol", "Identity"),
        Field("LeiF", "Symbol", "Identity"),
        Field("Counterparty", "Identifier", "Identity"),
    ];

    private static readonly string[] Columns = ["Id", "Ref", "Qty", "Net", "Flag"];

    private static readonly string[] Identify =
    [
        KeyRule,
        Symbol("Flag", "Persp"),
        Symbol("Flag", "Code"),
        Symbol("Flag", "AssetClass"),
        Symbol("Flag", "LeiF"),
    ];

    private static readonly string[] Parse = [Number("Qty", "Signed"), Number("Net", "NetCash")];

    private static RulePlan Of(int version, string ruleId, string[] identify, string[] derive) =>
        Compile(Profile(version, Columns, Fields, SideText(identify, Parse, derive, []))).Plan.Left.Rules.Single(rule => rule.RuleId == ruleId);

    private static RulePlan Of(int version, string ruleId, string derive) => Of(version, ruleId, Identify, [derive]);

    [Fact]
    public void An_argument_that_names_a_field_is_listed_as_a_field_the_rule_reads()
    {
        var rule = Of(2, "quantity.absolute", Call("quantity.absolute", "\"from\": \"Signed\", \"to\": \"Quantity\""));

        Assert.Contains("Signed", rule.ReadsFields, StringComparer.Ordinal);
    }

    [Fact]
    public void An_argument_that_names_a_listed_column_is_not_listed_as_a_field()
    {
        var rule = Of(2, "quantity.absolute", Call("quantity.absolute", "\"from\": \"Qty\", \"to\": \"Quantity\""));

        Assert.DoesNotContain("Qty", rule.ReadsFields, StringComparer.Ordinal);
        Assert.Equal(["Qty"], rule.ReadsColumns.Names);
    }

    [Fact]
    public void The_fields_a_rule_reads_whatever_its_arguments_say_stay_and_a_field_is_listed_once()
    {
        var rule = Of(
            2,
            "side.resolve",
            Call("side.resolve", "\"code\": \"Code\", \"quantity\": \"Qty\", \"invertWhen\": \"x\", \"perspective\": \"Persp\", \"asset\": \"AssetClass\""));

        Assert.Equal(["AssetClass", "Code", "Persp"], rule.ReadsFields.Order(StringComparer.Ordinal), StringComparer.Ordinal);
        Assert.Equal(rule.ReadsFields.Count, rule.ReadsFields.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void A_rule_that_rewrites_its_target_lists_the_target_and_the_field_its_perspective_names()
    {
        var rule = Of(2, "cash.toPerspective", Call("cash.toPerspective", "\"to\": \"NetCash\", \"perspective\": \"Persp\", \"invertWhen\": \"x\""));

        Assert.Equal(["NetCash", "Persp"], rule.ReadsFields.Order(StringComparer.Ordinal), StringComparer.Ordinal);
    }

    [Fact]
    public void A_party_rule_lists_the_field_its_from_names()
    {
        var rule = Of(2, "party.resolveLei", [.. Identify, Call("party.resolveLei", "\"from\": \"LeiF\", \"to\": \"Counterparty\"")], []);

        Assert.Equal(["LeiF"], rule.ReadsFields, StringComparer.Ordinal);
    }

    [Fact]
    public void Every_field_a_rule_of_a_trade_profile_reads_is_listed()
    {
        var plan = Compile(Trade(2)).Plan;

        foreach (var rule in plan.Left.Rules.Concat(plan.Right.Rules).Where(rule => rule.Reads is not null))
        {
            var named = rule.Reads!.Where(read => read.Read.Source is ReadSource.Field).Select(read => read.Read.Name);

            Assert.All(named, name => Assert.Contains(name, rule.ReadsFields, StringComparer.Ordinal));
            Assert.Equal(rule.ReadsFields.Count, rule.ReadsFields.Distinct(StringComparer.Ordinal).Count());
        }
    }

    [Fact]
    public void A_profile_of_format_version_1_lists_the_fields_the_rule_reads_as_it_always_did()
    {
        var rule = Of(1, "cash.toPerspective", Call("cash.toPerspective", "\"to\": \"NetCash\", \"perspective\": \"Persp\", \"invertWhen\": \"x\""));

        Assert.Equal(["NetCash"], rule.ReadsFields, StringComparer.Ordinal);
        Assert.Null(rule.Reads);
    }
}
