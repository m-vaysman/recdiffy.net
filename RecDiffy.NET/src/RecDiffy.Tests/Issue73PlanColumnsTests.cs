using static RecDiffy.Tests.Issue73ReadContractTests;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// Issue 73, the public plan. In a profile of format version 2 the source columns a rule is said to read are the columns its
// resolved reads name, so the plan never lists a column in one place and a field in another for the same name. Format version 1
// keeps the list it always had.
public class Issue73PlanColumnsTests
{
    private static readonly string[] Fields = [KeyField, Field("Signed", "Decimal", "Economic", 0), Field("Quantity", "Decimal", "Economic", 0), "{ \"name\": \"Kind\", \"type\": \"Symbol\", \"role\": \"Identity\" }"];

    private static readonly string[] Columns = ["Id", "Ref", "Qty", "Kind", "Desk"];

    private static string Side(string abs) => SideText([KeyRule, Symbol("Kind", "Kind")], [Number("Qty", "Signed")], [abs], []);

    private static RulePlan Absolute(int version, string abs) =>
        Compile(Profile(version, Columns, Fields, Side(abs))).Plan.Left.Rules.Single(rule => rule.RuleId is "quantity.absolute");

    [Fact]
    public void A_name_that_is_only_a_field_is_read_as_a_field_and_is_not_listed_as_a_column()
    {
        var rule = Absolute(2, Call("quantity.absolute", "\"from\": \"Signed\", \"to\": \"Quantity\""));

        var read = Assert.Single(rule.Reads!);
        Assert.Equal(ReadSource.Field, read.Read.Source);
        Assert.True(rule.ReadsColumns.IsKnown);
        Assert.Empty(rule.ReadsColumns.Names);
    }

    [Fact]
    public void A_name_the_side_lists_is_read_as_a_column_and_is_listed_as_one()
    {
        var rule = Absolute(2, Call("quantity.absolute", "\"from\": \"Qty\", \"to\": \"Quantity\""));

        Assert.Equal(ReadSource.Column, Assert.Single(rule.Reads!).Read.Source);
        Assert.Equal(["Qty"], rule.ReadsColumns.Names);
    }

    [Fact]
    public void A_condition_on_a_column_is_a_column_the_rule_reads()
    {
        var rule = Absolute(2, Call("quantity.absolute", "\"from\": \"Qty\", \"to\": \"Quantity\"", Equal("Desk", "A")));

        Assert.Equal(ReadSource.Column, rule.ConditionRead!.Source);
        Assert.Equal(["Qty", "Desk"], rule.ReadsColumns.Names);
    }

    [Fact]
    public void A_condition_on_a_field_is_not_a_column_the_rule_reads()
    {
        var rule = Absolute(2, Call("quantity.absolute", "\"from\": \"Qty\", \"to\": \"Quantity\"", Equal("Kind", "Bond")));

        Assert.Equal(ReadSource.Field, rule.ConditionRead!.Source);
        Assert.Equal(["Qty"], rule.ReadsColumns.Names);
    }

    [Fact]
    public void Every_rule_of_a_trade_profile_lists_as_columns_the_reads_that_are_columns_and_the_condition_when_it_is_one()
    {
        var plan = Compile(Trade(2)).Plan;

        foreach (var rule in plan.Left.Rules.Concat(plan.Right.Rules).Where(rule => rule.Reads is not null))
        {
            var columns = rule.Reads!.Where(read => read.Read.Source is ReadSource.Column).Select(read => read.Read.Name)
                .Concat(rule.ConditionRead is { Source: ReadSource.Column } condition ? [condition.Name] : []);

            Assert.True(rule.ReadsColumns.IsKnown, rule.RuleId);
            Assert.Equal(columns.Distinct(StringComparer.Ordinal), rule.ReadsColumns.Names, StringComparer.Ordinal);
        }
    }

    [Fact]
    public void A_profile_of_format_version_1_lists_the_column_of_that_name_as_it_always_did()
    {
        var rule = Absolute(1, Call("quantity.absolute", "\"from\": \"Signed\", \"to\": \"Quantity\""));

        Assert.Null(rule.Reads);
        Assert.Equal(["Signed"], rule.ReadsColumns.Names);
    }
}
