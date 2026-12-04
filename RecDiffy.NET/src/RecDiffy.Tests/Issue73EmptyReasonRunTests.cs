using RecDiffy.Results;
using RecDiffy.Rules;
using RecDiffy.RulePacks.Trading;
using static RecDiffy.Tests.Issue73ReadContractTests;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// Issue 73, empty reasons. When two rules write an empty value to one field of a row, the field keeps the less favourable reason,
// whichever rule ran first. These tests run whole reconciliations through a compiled profile in which a conditional rule and a
// fallback rule both write the field. Every profile declares a culture, and every table is the text of a file.
public class Issue73EmptyReasonRunTests
{
    private static readonly string[] Columns = ["Id", "Ref", "Desk", "Qty", "Qty3", "Amt"];

    private static readonly string[] Fields =
    [
        KeyField,
        Field("Quantity", "Decimal", "Economic", 2),
        Field("Amount", "Decimal", "Economic", 2),
    ];

    private static string Quantity(string desk, string column) =>
        Call("decimal.parse", "\"from\": \"" + column + "\", \"to\": \"Quantity\"", Equal("Desk", desk));

    private static string Rules(params string[] quantityRules) =>
        SideText([KeyRule], [.. quantityRules, Number("Amt", "Amount")], [], []);

    private static IReconciliationResult Run(string profile, string[] columns, string[] left, string[] right)
    {
        var compiled = Reconciler.Compile(ProfileDocument.Parse(profile), TradingRulePack.AddTo(RuleRegistry.CreateCore()));
        return Reconciler.Run(compiled, Source("left", columns, left), Source("right", columns, right), ReferenceDataSet.Empty);
    }

    private static RecordSource Source(string name, string[] columns, string[] row)
    {
        var map = columns.Select((column, index) => (column, index))
            .Aggregate(new SourceMap<string[]>(), (acc, pair) => acc.Text(pair.column, cells => cells[pair.index]));
        return RecordSources.FromObjects(name, new[] { row }, map);
    }

    private static ResultEntry Only(IReconciliationResult result) => Assert.Single(result.Entries);

    // The row's desk is blank. The rule for a blank desk writes the stated blank quantity first. The rule for desk A has a
    // condition that a blank desk leaves unknown, so it writes an unknown after it. Cell equality ignores the reason, so the
    // order of the two writes used to decide which reason the field kept.
    [Fact]
    public void A_stated_blank_followed_by_an_unknown_condition_leaves_the_field_unknown_in_format_2()
    {
        var side = Rules(Quantity("", "Qty"), Quantity("A", "Qty"));
        var profile = Profile(2, Columns, Columns, Fields, side, side, OnePath.Replace("@DIFF@", "", StringComparison.Ordinal));

        var entry = Only(Run(profile, Columns, ["L1", "T1", "", "", "", "10.00"], ["R1", "T1", "", "", "", "10.00"]));

        var quantity = Assert.Single(entry.Diffs, diff => diff.Field.Name == "Quantity");
        Assert.Equal(FieldOutcome.Unresolved, quantity.Outcome);
        Assert.Equal(FieldOutcome.Unresolved, entry.Outcome);
    }

    [Fact]
    public void The_same_two_rules_in_the_other_order_leave_the_field_unknown_too()
    {
        var side = Rules(Quantity("A", "Qty"), Quantity("", "Qty"));
        var profile = Profile(2, Columns, Columns, Fields, side, side, OnePath.Replace("@DIFF@", "", StringComparison.Ordinal));

        var entry = Only(Run(profile, Columns, ["L1", "T1", "", "", "", "10.00"], ["R1", "T1", "", "", "", "10.00"]));

        Assert.Equal(FieldOutcome.Unresolved, Assert.Single(entry.Diffs, diff => diff.Field.Name == "Quantity").Outcome);
    }

    [Fact]
    public void A_stated_blank_alone_is_still_a_blank_both_sides_state_and_the_entry_is_exact()
    {
        var side = Rules(Quantity("", "Qty"));
        var profile = Profile(2, Columns, Columns, Fields, side, side, OnePath.Replace("@DIFF@", "", StringComparison.Ordinal));

        var entry = Only(Run(profile, Columns, ["L1", "T1", "", "", "", "10.00"], ["R1", "T1", "", "", "", "10.00"]));

        Assert.Equal(FieldOutcome.Exact, entry.Outcome);
    }

    // Format version 1 compares a writer only with the writer before it, so the first and the third rule below both run for desk A.
    // The first states a blank. The third reads a column the source does not have, so it writes an empty value for another reason.
    // Format version 1 keeps the reason of the first write, as it always did, and the result is the one the base build gives.
    [Fact]
    public void Format_1_keeps_the_reason_of_the_first_empty_write()
    {
        var side = Rules(Quantity("A", "Qty"), Quantity("B", "Qty"), Quantity("A", "Qty3"));
        var profile = Profile(1, Columns, Columns, Fields, side, side, OnePath.Replace("@DIFF@", "", StringComparison.Ordinal));
        string[] present = ["Id", "Ref", "Desk", "Qty", "Amt"];

        var result = Run(profile, present, ["L1", "T1", "A", "", "10.00"], ["R1", "T1", "B", "5", "10.00"]);

        var quantity = Assert.Single(result.Entries.SelectMany(entry => entry.Diffs), diff => diff.Field.Name == "Quantity");
        Assert.Equal(FieldOutcome.Break, quantity.Outcome);
        Assert.Equal(EmptyReason.BlankInSource, quantity.Left.Reason);
        Assert.Equal(EmptyReason.NotEmpty, quantity.Right.Reason);
    }

    [Fact]
    public void A_row_that_is_not_in_a_format_2_run_keeps_the_reason_of_the_first_empty_write()
    {
        var row = RowContext.Create("k", Side.Left, new Dictionary<string, object?>(StringComparer.Ordinal));

        var written = row
            .Write("F", CanonicalCell.Null(FieldType.Decimal, EmptyReason.BlankInSource), "first", null, null)
            .Write("F", CanonicalCell.Null(FieldType.Decimal, EmptyReason.ColumnAbsent), "second", null, null);

        Assert.Equal(EmptyReason.BlankInSource, written.EmptyReasonOf("F"));
        Assert.Equal(EmptyReason.ColumnAbsent, (row with { KeepsLessFavourableReason = true })
            .Write("F", CanonicalCell.Null(FieldType.Decimal, EmptyReason.BlankInSource), "first", null, null)
            .Write("F", CanonicalCell.Null(FieldType.Decimal, EmptyReason.ColumnAbsent), "second", null, null)
            .EmptyReasonOf("F"));
    }
}
