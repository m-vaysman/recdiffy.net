using System.Text.Json;
using static RecDiffy.Tests.Issue73ReadContractTests;

namespace RecDiffy.Tests;

// Issue 73, the read contract in the public plan. The plan of a format version 2 profile lists every read: for each rule its
// condition and its arguments, for each compared field its conditions and the inputs of its attribution, and for each path
// its route. The plan and the hash of a format version 1 profile gain nothing.
public class Issue73ReadPlanTests
{
    private static readonly string[] ReadMembers = ["ConditionRead", "Reads", "WritesType", "WritesNumber", "RouteRead", "ApplicableWhenRead", "ToleranceWhenRead", "AttributionInputs"];

    private static readonly string[] ReadLines = ["when-read|", "read|", "writes|", "route-read|", "applicable-read|", "tolerance-when-read|", "input|"];

    private static string Text(ReadPlan? read) =>
        read is null ? "-" : $"{read.Source}:{read.Name}:{read.Type?.ToString() ?? "-"}:{read.Scale?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "-"}";

    private static string Text(RulePlan rule) =>
        $"{rule.RuleId} when {Text(rule.ConditionRead)} reads [{string.Join(", ", rule.Reads!.Select(read => $"{read.Argument ?? "-"}={Text(read.Read)}"))}] writes {rule.WritesType?.ToString() ?? "-"}:{rule.WritesNumber?.ToString() ?? "-"}";

    [Fact]
    public void The_plan_of_a_format_2_profile_lists_every_read()
    {
        var plan = Compile(Trade(2)).Plan;

        string[] expected =
        [
            "symbol.map when - reads [from=Column:Ref:-:-] writes Symbol:-",
            "symbol.map when - reads [from=Column:Kind:-:-] writes Symbol:-",
            "decimal.parse when Field:AssetClass:Symbol:- reads [from=Column:Px:-:-] writes Decimal:Source",
            "price.from32nds when Field:AssetClass:Symbol:- reads [from=Column:Px:-:-] writes Decimal:Source",
            "decimal.parse when - reads [from=Column:Accrued:-:-] writes Decimal:Source",
            "decimal.parse when Column:Desk:-:- reads [from=Column:Fee:-:-] writes Decimal:Source",
            "decimal.parse when - reads [from=Column:Net:-:-] writes Decimal:Source",
            "quantity.absolute when - reads [from=Column:Qty:-:-] writes Decimal:Source",
            "side.resolve when - reads [code=Column:Code:-:-, quantity=Column:Qty:-:-, asset=Field:AssetClass:Symbol:-] writes Symbol:-",
            "cash.toPerspective when - reads [perspective=Column:Persp:-:-, to=Field:NetCash:Decimal:2] writes Decimal:Derived",
            "required.present when - reads [fields=Field:Quantity:Decimal:0, fields=Field:Price:Decimal:6] writes -:-",
        ];
        Assert.Equal(expected, plan.Left.Rules.Select(Text), StringComparer.Ordinal);
        Assert.Equal(expected, plan.Right.Rules.Select(Text), StringComparer.Ordinal);

        var path = Assert.Single(plan.Paths);
        Assert.Null(path.RouteRead);
        var accrued = path.Compared.Single(compared => compared.Field.Name == "Accrued");
        Assert.Equal("Field:AssetClass:Symbol:-", Text(accrued.ApplicableWhenRead));
        Assert.Equal("Column:Desk:-:-", Text(accrued.ToleranceWhenRead));
        Assert.Null(accrued.AttributionInputs);
        var netCash = path.Compared.Single(compared => compared.Field.Name == "NetCash");
        Assert.Equal(
            ["Term Field:Quantity:Decimal:0", "Term Field:Price:Decimal:6", "Term Field:Accrued:Decimal:2", "Term Field:Fees:Decimal:2", "Selector Field:AssetClass:Symbol:-", "Selector Field:Side:Symbol:-"],
            netCash.AttributionInputs!.Select(input => $"{input.Role} {Text(input.Read)}"), StringComparer.Ordinal);
        Assert.All(path.Compared.Where(compared => compared.Field.Name is not ("Accrued" or "NetCash")), compared =>
        {
            Assert.Null(compared.ApplicableWhenRead);
            Assert.Null(compared.ToleranceWhenRead);
            Assert.Null(compared.AttributionInputs);
        });
    }

    [Fact]
    public void The_serialized_plan_of_a_format_2_profile_carries_the_reads()
    {
        var json = JsonSerializer.Serialize(Compile(Trade(2)).Plan);

        Assert.All(ReadMembers.Where(member => member is not "RouteRead"), member => Assert.Contains("\"" + member + "\":", json, StringComparison.Ordinal));
    }

    [Fact]
    public void The_plan_of_a_format_1_profile_gains_no_member()
    {
        var plan = Compile(Trade(1)).Plan;

        Assert.All(plan.Left.Rules.Concat(plan.Right.Rules), rule =>
        {
            Assert.Null(rule.ConditionRead);
            Assert.Null(rule.Reads);
            Assert.Null(rule.WritesType);
            Assert.Null(rule.WritesNumber);
        });
        Assert.All(plan.Paths, path => Assert.Null(path.RouteRead));
        Assert.All(plan.Paths.SelectMany(path => path.Compared), compared =>
        {
            Assert.Null(compared.ApplicableWhenRead);
            Assert.Null(compared.ToleranceWhenRead);
            Assert.Null(compared.AttributionInputs);
        });
        var json = JsonSerializer.Serialize(plan);
        Assert.All(ReadMembers, member => Assert.DoesNotContain("\"" + member + "\":", json, StringComparison.Ordinal));
    }

    [Fact]
    public void The_hash_of_a_format_2_profile_covers_its_reads_and_the_lines_of_a_format_1_profile_do_not_change()
    {
        var second = PlanHash.Canonical(Compile(Trade(2))).Split('\n');
        var first = PlanHash.Canonical(Compile(Trade(1))).Split('\n');

        Assert.All(ReadLines.Where(label => label is not "route-read|"), label => Assert.Contains(second, line => line.StartsWith(label, StringComparison.Ordinal)));
        Assert.DoesNotContain(first, line => ReadLines.Any(label => line.StartsWith(label, StringComparison.Ordinal)));
        Assert.Contains("read|from|Column|Px||", second, StringComparer.Ordinal);
        Assert.Contains("read|to|Field|NetCash|Decimal|2", second, StringComparer.Ordinal);
        Assert.Contains("when-read||Field|AssetClass|Symbol|", second, StringComparer.Ordinal);
        Assert.Contains("writes|Decimal|Derived", second, StringComparer.Ordinal);
        Assert.Contains("input|Selector|Field|Side|Symbol|", second, StringComparer.Ordinal);
        // Without the lines the reads add, and the format line, the two versions of one text have the same lines.
        Assert.Equal(first.Where(line => line != "format|1"), second.Where(line => line != "format|2" && ReadLines.Any(label => line.StartsWith(label, StringComparison.Ordinal)) is false), StringComparer.Ordinal);
    }
}
