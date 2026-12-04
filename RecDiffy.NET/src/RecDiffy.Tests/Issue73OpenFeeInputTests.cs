using RecDiffy.Results;
using RecDiffy.RulePacks.Trading;
using static RecDiffy.Tests.Issue73ReadContractTests;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// Issue 73, what "open" means for fees.inferFromNet. The documented zero for an accrued applies to a field the row holds no cell for,
// and to a blank the source states. It never applies to an accrued that a rule wrote as unknown, whatever reason that cell carries,
// EmptyReason.NeverWritten included: then the fee is unknown and a compared Fees is Unresolved. These are the cases F2, F5, F5b, F5c
// and E25c of the reviews, run through a compiled profile and the public API. Every profile declares a culture.
public class Issue73OpenFeeInputTests
{
    private static RecordSource Table(string side, string table)
    {
        var lines = table.Split('\n');
        var columns = lines[0].Split('|');
        var rows = lines.Skip(1)
            .Select(line => columns.Zip(line.Split('|')).ToDictionary(pair => pair.First, pair => pair.Second.Length == 0 ? null : pair.Second, StringComparer.Ordinal))
            .ToArray();
        return RecordSources.FromObjects(side, rows, columns.Aggregate(new SourceMap<Dictionary<string, string?>>(), (map, column) => map.Text(column, row => row.GetValueOrDefault(column))));
    }

    private static string Outcome(IReconciliationResult result, string field) =>
        result.Entries.SelectMany(entry => entry.Diffs).Where(diff => diff.Field.Name == field).Select(diff => diff.Outcome.ToString()).SingleOrDefault() ?? "none";

    private static string[] Whole(IReconciliationResult result) =>
        [.. result.Entries.Select(entry => entry.Alignment + "/" + entry.Outcome)];

    private static readonly string Never = Equal("Ref", "OTHER");

    private const string FeeColumns = "Id|Ref|Kind|Code|Qty|Px|Accr|Net|Fee|Flag";

    private static readonly string[] FeeFields =
    [
        KeyField,
        Field("AssetClass", "Symbol", "Identity"),
        Field("Side", "Symbol", "Identity"),
        Field("Gate", "Symbol", "Identity"),
        Field("Quantity", "Decimal", "Identity", 0),
        Field("Price", "Decimal", "Identity", 2),
        Field("Accrued", "Decimal", "Identity", 2),
        Field("AccrRaw", "Decimal", "Identity", 2),
        Field("NetCash", "Decimal", "Identity", 2),
        Field("Fees", "Decimal", "Economic", 2),
    ];

    private static readonly string GateRule = Call("symbol.map", "\"from\": \"Flag\", \"to\": \"Gate\"", Equal("Ref", "OTHER"));

    private static readonly string Absolute = Call("quantity.absolute", "\"from\": \"AccrRaw\", \"to\": \"Accrued\"");

    private static readonly string Infer = Call("fees.inferFromNet", "\"to\": \"Fees\"");

    private static string Parsed(string to, string? when = null) => Call("decimal.parse", "\"from\": \"Accr\", \"to\": \"" + to + "\"", when);

    private static string FeeSide(string accrued, bool absolute) =>
        SideText(
            [KeyRule, GateRule, Symbol("Kind", "AssetClass"), Symbol("Code", "Side")],
            [Number("Qty", "Quantity"), Number("Px", "Price"), accrued, Number("Net", "NetCash")],
            absolute ? [Absolute, Infer] : [Infer],
            []);

    private static readonly string Stating =
        SideText(
            [KeyRule, GateRule, Symbol("Kind", "AssetClass"), Symbol("Code", "Side")],
            [Number("Qty", "Quantity"), Number("Px", "Price"), Number("Accr", "Accrued"), Number("Net", "NetCash"), Number("Fee", "Fees")],
            [],
            []);

    private static IReconciliationResult RunFees(string accrued, bool absolute, string kind, string accr)
    {
        var json = Profile(2, FeeColumns.Split('|'), FeeColumns.Split('|'), FeeFields, FeeSide(accrued, absolute), Stating, OnePath.Replace("@DIFF@", "", StringComparison.Ordinal));
        var compiled = Reconciler.Compile(ProfileDocument.Parse(json), TradingRulePack.AddTo(RuleRegistry.CreateCore()));
        string Row(string id, string accrual, string net, string fee) => FeeColumns + "\n" + id + "|T1|" + kind + "|BUY|100|10.00|" + accrual + "|" + net + "|" + fee + "|X";
        return Reconciler.Run(compiled, Table("left", Row("L1", accr, "1015.00", "")), Table("right", Row("R1", "5.00", "1020.00", "15.00")), ReferenceDataSet.Empty);
    }

    // F5. Accrued is written by quantity.absolute from a field that was never written (its rule's condition is false), although the
    // file says 5.00. The rule tried to write Accrued and could not establish it: the fee is unknown. It does not take the documented
    // zero, which would give 15 and match the right side.
    [Fact]
    public void An_accrued_a_rule_wrote_as_unknown_from_a_field_never_written_does_not_take_the_documented_zero()
    {
        var result = RunFees(Parsed("AccrRaw", Never), true, "Equity", "5.00");

        Assert.Equal("Unresolved", Outcome(result, "Fees"));
        Assert.DoesNotContain("Matched/Exact", Whole(result), StringComparer.Ordinal);
    }

    // F5b. The same with the field's condition unknown.
    [Fact]
    public void An_accrued_a_rule_wrote_as_unknown_from_a_field_with_an_unknown_condition_is_unresolved()
    {
        var result = RunFees(Parsed("AccrRaw", Equal("Gate", "Y")), true, "Equity", "5.00");

        Assert.Equal("Unresolved", Outcome(result, "Fees"));
    }

    // F5c. The field is written: the accrued is read, the fee is 10 and the right side states 15.
    [Fact]
    public void An_accrued_a_rule_wrote_from_a_field_that_holds_a_number_is_read()
    {
        var result = RunFees(Parsed("AccrRaw"), true, "Equity", "5.00");

        Assert.Equal("Break", Outcome(result, "Fees"));
    }

    // F2. No rule wrote Accrued on the row, so there is no cell: the documented zero applies and the fee matches.
    [Fact]
    public void An_accrued_no_rule_wrote_takes_the_documented_zero_on_an_equity()
    {
        var result = RunFees(Parsed("Accrued", Never), false, "Equity", "5.00");

        Assert.Equal(["Matched/Exact"], Whole(result), StringComparer.Ordinal);
    }

    // E25c. A blank the file states is the documented zero on an equity, directly and through quantity.absolute.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_accrued_the_file_states_blank_takes_the_documented_zero_on_an_equity(bool throughAbsolute)
    {
        var result = RunFees(Parsed(throughAbsolute ? "AccrRaw" : "Accrued"), throughAbsolute, "Equity", "");

        Assert.Equal(["Matched/Exact"], Whole(result), StringComparer.Ordinal);
    }

    // The default is for an equity or a forward only: a bond whose accrued a rule wrote as unknown from a field never written is unresolved.
    [Fact]
    public void A_bond_whose_accrued_a_rule_wrote_as_unknown_from_a_field_never_written_is_unresolved()
    {
        var result = RunFees(Parsed("AccrRaw", Never), true, "Bond", "5.00");

        Assert.Equal("Unresolved", Outcome(result, "Fees"));
    }
}
