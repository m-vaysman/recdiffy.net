using RecDiffy.Results;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// B7. A result states its own counts, and a reader can recount them from the entries and rows it received.
public class SemanticsGroupB7Tests
{
    private const string Header = "Id,Ref,Fee\n";

    private static IReconciliationResult RunMixed() => Run(
        Profile([KeyField, Field("Fees", "Decimal", "Economic", 2)], Side([KeyRule], [Number("Fee", "Fees")]), ""),
        Header + "L1,T1,1.00\nL2,T9,1.00\nL3,T3,abc",
        Header + "R1,T1,1.00\nR2,T8,1.00");

    private static SideCounts Recount(IReconciliationResult result, string source)
    {
        var rows = result.Rows.Where(row => row.Row.Source == source).ToArray();
        int Count(Disposition disposition) => rows.Count(row => row.Disposition == disposition);
        return new SideCounts(
            rows.Length,
            Count(Disposition.Matched),
            Count(Disposition.Ambiguous),
            Count(Disposition.SearchIncomplete),
            Count(Disposition.LeftOnly) + Count(Disposition.RightOnly),
            rows.Count(row => row.EntryId is { } id && result.Entries.Single(entry => entry.Id == id).PathId.Length == 0 && row.Disposition is Disposition.LeftOnly or Disposition.RightOnly),
            Count(Disposition.Quarantined),
            Count(Disposition.Suppressed));
    }

    [Fact]
    public void The_counts_state_the_entries_and_what_became_of_each_sides_rows()
    {
        var counts = RunMixed().Counts;

        Assert.Equal(3, counts.Entries);
        Assert.Equal(new SideCounts(3, 1, 0, 0, 1, 0, 1, 0), counts.Left);
        Assert.Equal(new SideCounts(2, 1, 0, 0, 1, 0, 0, 0), counts.Right);
    }

    [Fact]
    public void The_rows_read_are_the_sum_of_the_categories_on_each_side()
    {
        var counts = RunMixed().Counts;

        Assert.All([counts.Left, counts.Right], side =>
            Assert.Equal(side.Read, side.Matched + side.Ambiguous + side.SearchIncomplete + side.Unmatched + side.Quarantined + side.Suppressed));
    }

    [Fact]
    public void A_recount_from_the_entries_and_rows_gives_the_same_counts()
    {
        var result = RunMixed();

        Assert.Equal(result.Entries.Length, result.Counts.Entries);
        Assert.Equal(Recount(result, "left"), result.Counts.Left);
        Assert.Equal(Recount(result, "right"), result.Counts.Right);
    }

    [Fact]
    public void The_summary_already_counting_quarantined_rows_agrees_with_the_counts()
    {
        var result = RunMixed();

        Assert.Equal(result.Summary.Quarantined, result.Counts.Left.Quarantined + result.Counts.Right.Quarantined);
        Assert.Equal(result.Summary.Suppressed, result.Counts.Left.Suppressed + result.Counts.Right.Suppressed);
    }
}
