using RecDiffy.Results;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// B3. The summary states, per path and compared field, what was done with the field over the matched entries.
public class SemanticsGroupB3Tests
{
    private static string ConditionProfile() => Profile(
        [KeyField, "{ \"name\": \"AssetClass\", \"type\": \"Symbol\", \"role\": \"Identity\" }", Field("Amount", "Decimal", "Economic", 2)],
        Side([KeyRule, Symbol("Kind", "AssetClass")], [Number("Amount", "Amount")]),
        "\"Amount\": { \"tolerance\": { \"absolute\": 1 }, \"applicableWhen\": { \"field\": \"AssetClass\", \"equals\": \"Bond\" } }");

    private const string Header = "Id,Ref,Kind,Amount\n";

    private static IReconciliationResult RunMixed() => Run(
        ConditionProfile(),
        Header + "L1,T1,Bond,1.00\nL2,T2,Swap,1.00\nL3,T3,Bond,1.00\nL4,T4,Bond,\nL5,T5,Bond,1.00\nL6,T6,Bond,1.00",
        Header + "R1,T1,Bond,1.00\nR2,T2,Swap,9.00\nR3,T3,Bond,5.00\nR4,T4,Bond,\nR5,T5,Bond,1.50\nR6,T6,Bond,");

    [Fact]
    public void Each_field_counts_what_happened_to_it_in_the_declared_order()
    {
        var coverage = RunMixed().Summary.Coverage();

        Assert.Equal(["TradeId", "Amount"], coverage.Select(row => row.Field), StringComparer.Ordinal);
        Assert.Equal(new FieldCoverage("all", "TradeId", 6, 6, 6, 0, 0, 0, 0, 0, 0), coverage[0]);
        Assert.Equal(new FieldCoverage("all", "Amount", 6, 5, 1, 1, 0, 1, 0, 1, 2), coverage[1]);
    }

    [Fact]
    public void Pairs_are_the_sum_of_the_categories_and_measured_agrees_with_the_entries()
    {
        var result = RunMixed();

        Assert.All(result.Summary.Coverage(), row =>
        {
            Assert.True(row.PlainAgreements >= 0);
            Assert.Equal(row.Pairs, row.PlainAgreements + row.BlankOnBoth + row.UnknownOnBoth + row.SkippedByCondition + row.Explained + row.WithinTolerance + row.Breaks);
            Assert.Equal(row.Pairs - row.SkippedByCondition, row.Measured);
        });
        Assert.Equal(
            result.Entries.Where(entry => entry.Alignment == Alignment.Matched).Sum(entry => entry.FieldsMeasured),
            result.Summary.Coverage().Sum(row => row.Measured));
        Assert.Equal(result.Summary.Matched, result.Summary.Coverage().Max(row => row.Pairs));
    }

    [Fact]
    public void A_path_with_no_matched_entry_has_rows_of_zeros()
    {
        var coverage = Run(ConditionProfile(), Header + "L1,T1,Bond,1.00", Header + "R1,T2,Bond,1.00").Summary.Coverage();

        Assert.Equal(2, coverage.Length);
        Assert.All(coverage, row => Assert.Equal(0, row.Pairs + row.Measured + row.PlainAgreements + row.Breaks));
    }

    [Fact]
    public void The_coverage_is_the_same_on_every_run()
    {
        Assert.Equal(RunMixed().Summary.Coverage().AsEnumerable(), RunMixed().Summary.Coverage().AsEnumerable());
        Assert.Equal(RunMixed().Summary, RunMixed().Summary);
    }
}
