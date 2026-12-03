using static RecDiffy.Tests.SemanticsGroupAHarness;
using static RecDiffy.Tests.SemanticsGroupCHarness;

namespace RecDiffy.Tests;

// Group A8b: in format version 2 each side lists its source columns (MissingColumns), which switches the column check on
// everywhere, and a condition on a compared field names a declared field or a column that both sides list, because the
// condition is held against the left row and the right row. Version 1 keeps the list optional.
public class SemanticsGroupA8bTests
{
    private static readonly string[] KindColumns = ["Id", "Ref", "Kind", "Amt"];

    private static readonly string KindFields = string.Join(", ", KeyField, Field("AssetClass", "Symbol", "Identity"), Field("Amount", "Decimal", "Economic", 2));

    private static readonly string[] KindIdentify = [KeyRule, Symbol("Kind", "AssetClass")];

    private static string Kind(int version, string diffFields, bool columnsListed = true, string[]? right = null) =>
        Build(version, fields: KindFields, identify: KindIdentify, diffFields: diffFields, columns: KindColumns, rightColumns: right, columnsListed: columnsListed);

    private const string D7 = "\"Amount\": { \"applicableWhen\": { \"field\": \"AsetClass\", \"equals\": \"Bond\" } }";

    private const string D8 = "\"Amount\": { \"tolerance\": { \"absolute\": 1000, \"when\": { \"field\": \"AsetClass\", \"notEquals\": \"Swap\" } } }";

    [Fact]
    public void A_version_two_profile_that_lists_no_columns_is_refused_on_both_sides()
    {
        var errors = Refusal(Build(2, columnsListed: false));

        Assert.Equal(["MissingColumns", "MissingColumns"], errors.Select(error => error.Code), StringComparer.Ordinal);
        Assert.Equal(
            "sources.left.columns: version 2 requires the left side to list every source column it reads. Write \"columns\": [\"Id\", \"Ref\"] with the names the left file has.",
            errors[0].Message);
        Assert.StartsWith("sources.right.columns:", errors[1].Message, StringComparison.Ordinal);
        Assert.Equal(1, Compile(Build(1, columnsListed: false)).FormatVersion);
    }

    [Fact]
    public void A_version_two_profile_that_lists_one_side_only_is_refused_for_the_other()
    {
        var text = Build(2).Replace("\"right\": { \"rowKey\": \"Id\", \"columns\": [\"Id\", \"Ref\", \"Amt\"] }", "\"right\": { \"rowKey\": \"Id\" }", StringComparison.Ordinal);

        var error = Only(text);

        Assert.Equal("MissingColumns", error.Code);
        Assert.StartsWith("sources.right.columns:", error.Message, StringComparison.Ordinal);
        Assert.Equal(1, Compile(text.Replace("\"formatVersion\": 2", "\"formatVersion\": 1", StringComparison.Ordinal)).FormatVersion);
    }

    [Fact]
    public void D7_a_condition_on_a_name_that_is_neither_a_field_nor_a_column_compiles_in_version_one_without_a_list()
    {
        Assert.Equal(1, Compile(Kind(1, D7, columnsListed: false)).FormatVersion);
    }

    [Fact]
    public void D7_the_same_condition_is_refused_in_version_two_once_the_columns_are_listed()
    {
        var error = Only(Kind(2, D7));

        Assert.Equal("UnknownColumn", error.Code);
        Assert.Equal(
            "Path 'all' applicableWhen for 'Amount' names 'AsetClass' on the left and right sides, which is neither a declared field nor a column listed in sources.left.columns or sources.right.columns.",
            error.Message);
    }

    [Fact]
    public void D8_a_tolerance_condition_on_a_name_that_holds_nothing_compiles_in_version_one_without_a_list()
    {
        Assert.Equal(1, Compile(Kind(1, D8, columnsListed: false)).FormatVersion);
    }

    [Fact]
    public void D8_the_same_tolerance_condition_is_refused_in_version_two_once_the_columns_are_listed()
    {
        var error = Only(Kind(2, D8));

        Assert.Equal("UnknownColumn", error.Code);
        Assert.StartsWith("Path 'all' tolerance when for 'Amount' names 'AsetClass'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_condition_on_a_column_that_only_one_side_lists_is_refused_in_version_two_and_accepted_in_version_one()
    {
        const string Condition = "\"Amount\": { \"applicableWhen\": { \"field\": \"Desk\", \"equals\": \"A\" } }";
        string[] withDesk = ["Id", "Ref", "Kind", "Amt", "Desk"];
        var twoLeft = Build(2, fields: KindFields, identify: KindIdentify, diffFields: Condition, columns: withDesk, rightColumns: KindColumns);
        var oneLeft = twoLeft.Replace("\"formatVersion\": 2", "\"formatVersion\": 1", StringComparison.Ordinal);

        var error = Only(twoLeft);

        Assert.Equal("UnknownColumn", error.Code);
        Assert.Equal(
            "Path 'all' applicableWhen for 'Amount' names 'Desk', which is listed in sources.left.columns but not in sources.right.columns. A diff condition is evaluated on both rows, so both sides must list it.",
            error.Message);
        Assert.Equal(1, Compile(oneLeft).FormatVersion);
    }

    [Fact]
    public void A_condition_on_a_column_that_both_sides_list_compiles_in_version_two()
    {
        string[] withDesk = ["Id", "Ref", "Kind", "Amt", "Desk"];
        var text = Build(2, fields: KindFields, identify: KindIdentify, diffFields: "\"Amount\": { \"applicableWhen\": { \"field\": \"Desk\", \"equals\": \"A\" } }", columns: withDesk);

        Assert.Equal(2, Compile(text).FormatVersion);
    }

    [Fact]
    public void A_condition_on_a_declared_field_needs_no_column()
    {
        var text = Kind(2, "\"Amount\": { \"applicableWhen\": { \"field\": \"AssetClass\", \"equals\": \"Bond\" } }");

        Assert.Equal(2, Compile(text).FormatVersion);
    }

    [Fact]
    public void A_rule_that_reads_a_column_the_side_does_not_list_is_refused_in_version_two_and_accepted_in_version_one_without_a_list()
    {
        string[] parse = [Number("Qty", "Amount")];

        var errors = Refusal(Build(2, parse: parse));

        Assert.Equal(["UnknownColumn", "UnknownColumn"], errors.Select(error => error.Code), StringComparer.Ordinal);
        Assert.Equal(
            "normalization.left.parse[0].from names 'Qty' on the left side, which is neither a declared field nor a column listed in sources.left.columns.",
            errors[0].Message);
        Assert.Equal(1, Compile(Build(1, parse: parse, columnsListed: false)).FormatVersion);
    }
}
