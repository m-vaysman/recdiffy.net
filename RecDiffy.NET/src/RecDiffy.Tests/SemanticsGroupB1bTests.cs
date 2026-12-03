using RecDiffy.Results;
using RecDiffy.RulePacks.Trading;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// B1b. A column that is not in the row is not a blank cell: only a column that is there and empty is BlankInSource.
public class SemanticsGroupB1bTests
{
    private static string FeeProfile() => Profile([KeyField, Field("Fees", "Decimal", "Economic", 2)], Side([KeyRule], [Number("Fee", "Fees")]), "");

    private static ResultEntry Matched(IReconciliationResult result) => Assert.Single(result.Entries, entry => entry.Alignment == Alignment.Matched);

    private static EmptyReason Left(IReconciliationResult result) => result.Projection(Matched(result).Id, Side.Left)["Fees"].Reason;

    [Fact]
    public void A_column_that_is_not_in_the_row_is_column_absent()
    {
        var result = Run(FeeProfile(), "Id,Ref\nL1,T1", "Id,Ref,Fee\nR1,T1,1.00");

        Assert.Equal(EmptyReason.ColumnAbsent, Left(result));
    }

    [Fact]
    public void A_column_present_with_a_null_is_blank_in_source()
    {
        var map = new SourceMap<string[]>().Text("Id", row => row[0]).Text("Ref", row => row[1]).Text("Fee", _ => null);
        var result = Reconciler.Run(
            Reconciler.Compile(ProfileDocument.Parse(FeeProfile()), TradingRulePack.AddTo(RuleRegistry.CreateCore())),
            RecordSources.FromObjects("left", [new[] { "L1", "T1" }], map),
            RecordSources.FromObjects("right", [new[] { "R1", "T1" }], map),
            ReferenceDataSet.Empty);

        Assert.Equal(EmptyReason.BlankInSource, Left(result));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_column_present_with_empty_or_whitespace_text_is_blank_in_source(string text)
    {
        var result = Run(FeeProfile(), "Id,Ref,Fee\nL1,T1," + text, "Id,Ref,Fee\nR1,T1,1.00");

        Assert.Equal(EmptyReason.BlankInSource, Left(result));
    }

    [Fact]
    public void A_missing_column_on_one_side_and_a_blank_on_the_other_is_unknown_on_both_and_not_blank_on_both()
    {
        var entry = Matched(Run(FeeProfile(), "Id,Ref\nL1,T1", "Id,Ref,Fee\nR1,T1,"));

        var item = Assert.Single(entry.Evidence);
        Assert.Equal((EvidenceState.UnknownOnBoth, EmptyReason.ColumnAbsent, EmptyReason.BlankInSource), (item.State, item.Left, item.Right));
        Assert.Equal(FieldOutcome.Exact, entry.Outcome);
    }

    [Fact]
    public void Two_blank_cells_are_still_blank_on_both()
    {
        var entry = Matched(Run(FeeProfile(), "Id,Ref,Fee\nL1,T1,", "Id,Ref,Fee\nR1,T1,"));

        Assert.Equal(EvidenceState.BlankOnBoth, Assert.Single(entry.Evidence).State);
    }
}
