using RecDiffy.Rules;

namespace RecDiffy.Tests;

public class CanonicalTableTests
{
    [Fact]
    public void Rounds_a_midpoint_with_the_profile_mode() =>
        Assert.Equal(1.2m, Rounding.Round(1.25m, 1, MidpointMode.ToEven));

    [Fact]
    public void Keeps_decimal_columns_unboxed()
    {
        var table = RecordTable.FromRows(
            [new FieldDeclaration("Quantity", FieldType.Decimal, FieldRole.Economic, 2)],
            [new Dictionary<string, CanonicalCell>(StringComparer.Ordinal) { ["Quantity"] = CanonicalCell.FromDecimal(1.25m) }]);

        Assert.Equal(1.25m, table.DecimalColumn("Quantity")[0]);
        Assert.False(table.IsNull(0, "Quantity"));
    }

    [Fact]
    public void Parses_a_decimal_without_changing_the_input_row_object()
    {
        var row = RowContext.Create("A", Side.Left, new Dictionary<string, object?>(StringComparer.Ordinal) { ["Quantity"] = "1.005" });
#pragma warning disable CS0618 // DecimalParseRule is obsolete; this test still covers it.
        var rule = new DecimalParseRule("Quantity", "Quantity", 2, MidpointMode.AwayFromZero);
#pragma warning restore CS0618
        var updated = row;
        rule.Apply(ref updated);

        Assert.True(row.IsNull("Quantity"));
        Assert.Equal(1.01m, updated.Values["Quantity"].Number);
    }

    [Fact]
    public void Interns_the_same_symbol_to_one_id()
    {
        var (once, first) = InternPool.Empty.InternSymbol("BUY");
        var (_, second) = once.InternSymbol("BUY");
        var (_, other) = once.InternSymbol("SELL");

        Assert.Equal(first, second);
        Assert.NotEqual(first, other);
    }
}
