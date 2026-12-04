using RecDiffy.Results;
using RecDiffy.RulePacks.Trading;
using static RecDiffy.Tests.Issue73ReadContractTests;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// Issue 73, fees.inferFromNet in a format version 2 profile. The rule documents that an accrued which is blank counts as zero on an
// Equity or a Forward. That default is for a blank the source states, and for a field no rule wrote. It is never for an accrued
// that a rule tried to write and could not establish: then the fee is unknown, and a compared Fees is Unresolved. These are the
// cases E25a to E25d of the second review, run through a compiled profile and the public API. Every profile declares a culture.
public class Issue73FeesFromNetTests
{
    private const string Columns = "Id|Ref|Kind|Code|Qty|Px|Accr|Net|Fee|Flag";

    private static readonly string[] Fields =
    [
        KeyField,
        Field("AssetClass", "Symbol", "Identity"),
        Field("Side", "Symbol", "Identity"),
        Field("Gate", "Symbol", "Identity"),
        Field("Quantity", "Decimal", "Identity", 0),
        Field("Price", "Decimal", "Identity", 2),
        Field("Accrued", "Decimal", "Identity", 2),
        Field("NetCash", "Decimal", "Identity", 2),
        Field("Fees", "Decimal", "Economic", 2),
    ];

    private static readonly string Gate = Call("symbol.map", "\"from\": \"Flag\", \"to\": \"Gate\"", Equal("Ref", "OTHER"));

    private static readonly string Infer = Call("fees.inferFromNet", "\"to\": \"Fees\"");

    private static string Inferring(string accrued) =>
        SideText(
            [KeyRule, Gate, Symbol("Kind", "AssetClass"), Symbol("Code", "Side")],
            [Number("Qty", "Quantity"), Number("Px", "Price"), accrued, Number("Net", "NetCash")],
            [Infer],
            []);

    private static readonly string Stating =
        SideText(
            [KeyRule, Gate, Symbol("Kind", "AssetClass"), Symbol("Code", "Side")],
            [Number("Qty", "Quantity"), Number("Px", "Price"), Number("Accr", "Accrued"), Number("Net", "NetCash"), Number("Fee", "Fees")],
            [],
            []);

    private static RecordSource Table(string side, string table)
    {
        var lines = table.Split('\n');
        var columns = lines[0].Split('|');
        var rows = lines.Skip(1)
            .Select(line => columns.Zip(line.Split('|')).ToDictionary(pair => pair.First, pair => pair.Second.Length == 0 ? null : pair.Second, StringComparer.Ordinal))
            .ToArray();
        return RecordSources.FromObjects(side, rows, columns.Aggregate(new SourceMap<Dictionary<string, string?>>(), (map, column) => map.Text(column, row => row.GetValueOrDefault(column))));
    }

    private static string Row(string id, string kind, string accrued, string net, string fee) =>
        Columns + "\n" + id + "|T1|" + kind + "|BUY|100|10.00|" + accrued + "|" + net + "|" + fee + "|X";

    private static IReconciliationResult Run(int version, string accruedRule, string kind, string accrued)
    {
        var left = Profile(version, Split(Columns), Fields, Inferring(accruedRule), Stating);
        var compiled = Reconciler.Compile(ProfileDocument.Parse(left), TradingRulePack.AddTo(RuleRegistry.CreateCore()));
        return Reconciler.Run(
            compiled,
            Table("left", Row("L1", kind, accrued, "1015.00", "")),
            Table("right", Row("R1", kind, "5.00", "1020.00", "15.00")),
            ReferenceDataSet.Empty);
    }

    private static string[] Split(string columns) => columns.Split('|');

    private static string Profile(int version, string[] columns, string[] fields, string left, string right) =>
        Issue73ReadContractTests.Profile(version, columns, columns, fields, left, right, OnePath.Replace("@DIFF@", "", StringComparison.Ordinal));

    private static string Outcome(IReconciliationResult result, string field) =>
        result.Entries.SelectMany(entry => entry.Diffs).Where(diff => diff.Field.Name == field).Select(diff => diff.Outcome.ToString()).SingleOrDefault() ?? "none";

    private static string[] Whole(IReconciliationResult result) =>
        [.. result.Entries.Select(entry => entry.Alignment + "/" + entry.Outcome)];

    private static readonly string Plain = Number("Accr", "Accrued");

    private static readonly string UnknownCondition = Call("decimal.parse", "\"from\": \"Accr\", \"to\": \"Accrued\"", Equal("Gate", "Y"));

    private static readonly string NeverRun = Call("decimal.parse", "\"from\": \"Accr\", \"to\": \"Accrued\"", Equal("Ref", "OTHER"));

    // E25a, the control. The accrued is read: 1015 less 1000 less 5 is a fee of 10, and the right side states 15.
    [Fact]
    public void An_accrued_that_is_read_gives_a_fee_that_breaks_against_a_different_stated_fee()
    {
        var result = Run(2, Plain, "Equity", "5.00");

        Assert.Equal("Break", Outcome(result, "Fees"));
    }

    // E25b. The rule that writes Accrued has a condition that is unknown on the row, so Accrued is unknown although the file says
    // 5.00. The fee must not be inferred as if the accrued were zero: it would be 15, equal to the right side, and the row Exact.
    [Fact]
    public void An_accrued_whose_writer_has_an_unknown_condition_makes_the_fee_unresolved_on_an_equity()
    {
        var result = Run(2, UnknownCondition, "Equity", "5.00");

        Assert.Equal("Unresolved", Outcome(result, "Fees"));
        Assert.DoesNotContain("Matched/Exact", Whole(result), StringComparer.Ordinal);
    }

    [Fact]
    public void An_accrued_whose_writer_has_an_unknown_condition_makes_the_fee_unresolved_on_a_forward()
    {
        var result = Run(2, UnknownCondition, "Forward", "5.00");

        Assert.Equal("Unresolved", Outcome(result, "Fees"));
        Assert.DoesNotContain("Matched/Exact", Whole(result), StringComparer.Ordinal);
    }

    // E25c. The accrued is a blank the file states. The rule documents zero for an equity, so the fee is 15, equal to the right side.
    [Fact]
    public void An_accrued_the_file_states_blank_counts_as_zero_on_an_equity()
    {
        var result = Run(2, Plain, "Equity", "");

        Assert.Equal(["Matched/Exact"], Whole(result), StringComparer.Ordinal);
    }

    // E25d. The accrued is N/A: the row is quarantined by decimal.parse and nothing is compared.
    [Fact]
    public void An_accrued_that_cannot_be_read_quarantines_the_row_and_is_not_zero()
    {
        var result = Run(2, Plain, "Equity", "N/A");

        Assert.DoesNotContain("Matched/Exact", Whole(result), StringComparer.Ordinal);
        Assert.Equal(1, result.Summary.Quarantined);
    }

    // The rule that writes Accrued does not run on this row, because its condition is false. The profile says nothing for Accrued
    // here, so the documented default applies: an equity's accrued is zero.
    [Fact]
    public void An_accrued_no_rule_wrote_keeps_the_documented_default_of_zero_on_an_equity()
    {
        var result = Run(2, NeverRun, "Equity", "5.00");

        Assert.Equal(["Matched/Exact"], Whole(result), StringComparer.Ordinal);
    }

    // The default is for an equity or a forward only. A bond needs its accrued, so a bond whose accrued is not established is
    // unresolved whether the accrued is unknown or no rule wrote it.
    [Theory]
    [InlineData("unknown")]
    [InlineData("never")]
    public void A_bond_whose_accrued_is_not_established_has_an_unresolved_fee(string kind)
    {
        var rule = kind is "unknown" ? UnknownCondition : NeverRun;
        var result = Run(2, rule, "Bond", "5.00");

        Assert.Equal("Unresolved", Outcome(result, "Fees"));
        Assert.DoesNotContain("Matched/Exact", Whole(result), StringComparer.Ordinal);
    }

    // Format version 1 does not know an unknown condition: it keeps reading an empty accrued as zero on an equity, as it always did.
    [Fact]
    public void A_profile_of_format_version_1_reads_an_empty_accrued_as_zero_on_an_equity_as_it_did()
    {
        var result = Run(1, Plain, "Equity", "");

        Assert.Equal(["Matched/Exact"], Whole(result), StringComparer.Ordinal);
    }
}
