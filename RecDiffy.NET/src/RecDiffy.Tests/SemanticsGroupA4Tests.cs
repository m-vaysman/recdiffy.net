using RecDiffy.Results;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// A4. A one-sided null is a Break with no numeric delta, not a difference of 0.
public class SemanticsGroupA4Tests
{
    private static string FeesProfile() => Profile(
        [KeyField, Field("Fees", "Decimal", "Economic", 2), Field("Day", "Date", "Economic")],
        Side([KeyRule], [Number("Fee", "Fees"), "{ \"rule\": \"date.parse\", \"from\": \"Day\", \"to\": \"Day\", \"formats\": [ \"yyyy-MM-dd\" ] }"]),
        "");

    [Fact]
    public void A_decimal_present_on_one_side_only_is_a_break_with_no_numeric_delta()
    {
        var result = Run(FeesProfile(), "Id,Ref,Fee,Day\nL1,T1,1.00,2025-01-01", "Id,Ref,Fee,Day\nR1,T1,,2025-01-01");

        var diff = Assert.Single(result.Entries.SelectMany(entry => entry.Diffs));
        Assert.Equal(FieldOutcome.Break, diff.Outcome);
        Assert.Equal(DeltaKind.None, diff.Delta.Kind);
    }

    [Fact]
    public void A_date_present_on_one_side_only_is_a_break_with_no_delta()
    {
        var result = Run(FeesProfile(), "Id,Ref,Fee,Day\nL1,T1,1.00,2025-01-01", "Id,Ref,Fee,Day\nR1,T1,1.00,");

        var diff = Assert.Single(result.Entries.SelectMany(entry => entry.Diffs));
        Assert.Equal(FieldOutcome.Break, diff.Outcome);
        Assert.Equal(DeltaKind.None, diff.Delta.Kind);
    }

    // The control: two present values that differ still carry a number.
    [Fact]
    public void Two_present_decimals_that_differ_still_carry_a_numeric_delta()
    {
        var result = Run(FeesProfile(), "Id,Ref,Fee,Day\nL1,T1,1.00,2025-01-01", "Id,Ref,Fee,Day\nR1,T1,2.50,2025-01-01");

        var diff = Assert.Single(result.Entries.SelectMany(entry => entry.Diffs));
        Assert.Equal(DeltaKind.Number, diff.Delta.Kind);
        Assert.Equal(1.50m, diff.Delta.Number);
    }
}
