using System.Collections.Immutable;
using RecDiffy.Results;
using RecDiffy.RulePacks.Trading;
using static RecDiffy.Tests.Issue73ReadContractTests;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// Issue 73, the trading rules that read a name. In a profile of format version 2, side.resolve, cash.toPerspective,
// party.resolveLei and party.resolveAlias read what the compiled profile says each argument names: a column the side lists
// is read from the source and nothing else, and a name that is only a field is read as the field. A blank is blank, an
// unreadable cell is unreadable, and a value that is not established is never read as an answer. These are the cases of the
// second review (A12a to A12g, M12h), run through a compiled profile and the public API. Every profile declares a culture.
public class Issue73TradingReadTests
{
    private const string SideColumns = "Id|Ref|Kind|Qty|Quantity|Code";

    private static readonly string[] SideFields =
    [
        KeyField,
        Field("AssetClass", "Symbol", "Identity"),
        Field("Side", "Symbol", "Economic"),
        Field("Code", "Symbol", "Identity"),
        Field("Quantity", "Decimal", "Identity", 0),
    ];

    private static readonly string[] CashFields = [KeyField, Field("Persp", "Symbol", "Identity"), Field("Gate", "Symbol", "Identity"), Field("NetCash", "Decimal", "Economic", 2)];

    private static readonly string CashCall = Call("cash.toPerspective", "\"to\": \"NetCash\", \"perspective\": \"Persp\", \"invertWhen\": \"DEALER\"");

    private static RecordSource Table(string side, string table)
    {
        var lines = table.Split('\n');
        var columns = lines[0].Split('|');
        var rows = lines.Skip(1)
            .Select(line => columns.Zip(line.Split('|')).ToDictionary(pair => pair.First, pair => pair.Second.Length == 0 ? null : pair.Second, StringComparer.Ordinal))
            .ToArray();
        return RecordSources.FromObjects(side, rows, columns.Aggregate(new SourceMap<Dictionary<string, string?>>(), (map, column) => map.Text(column, row => row.GetValueOrDefault(column))));
    }

    private static CompiledProfile Compiled(string json) =>
        Reconciler.Compile(ProfileDocument.Parse(json), TradingRulePack.AddTo(RuleRegistry.CreateCore()));

    private static IReconciliationResult Run(CompiledProfile compiled, string left, string right, ReferenceDataSet? reference = null) =>
        Reconciler.Run(compiled, Table("left", left), Table("right", right), reference ?? ReferenceDataSet.Empty);

    private static string Side2(string[] columns, string[] fields, string left, string right) =>
        Profile(2, columns, columns, fields, left, right, OnePath.Replace("@DIFF@", "", StringComparison.Ordinal));

    private static string SideRule(string identify) =>
        SideText([KeyRule, Symbol("Kind", "AssetClass"), .. identify.Length == 0 ? Array.Empty<string>() : [identify]], [Number("Qty", "Quantity")], [Call("side.resolve", "\"code\": \"Code\", \"quantity\": \"Quantity\"")], []);

    private static string[] Columns(string table) => table.Split('|');

    private static string Outcome(IReconciliationResult result, string field) =>
        result.Entries.SelectMany(entry => entry.Diffs).Where(diff => diff.Field.Name == field).Select(diff => diff.Outcome.ToString()).SingleOrDefault() ?? "none";

    private static string[] DiagnosticCodes(IReconciliationResult result, string ruleId) =>
        [.. result.Rows.SelectMany(row => row.Diagnostics).Where(diagnostic => diagnostic.RuleId == ruleId).Select(diagnostic => diagnostic.Code).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    private static string[] Whole(IReconciliationResult result) =>
        [.. result.Entries.Select(entry => entry.Alignment + "/" + entry.Outcome)];

    private static CompiledProfile SideProfile() =>
        Compiled(Side2(Columns(SideColumns), SideFields, SideRule(""), SideRule("")));

    // A12a. The quantity argument names the listed column Quantity. The left file says N/A, and the field of the same name
    // holds -10 because decimal.parse read Qty. The unreadable cell is not replaced by the field, so the side cannot be decided.
    [Fact]
    public void A_listed_quantity_column_that_is_unreadable_is_not_replaced_by_the_field_of_the_same_name()
    {
        var result = Run(SideProfile(), SideColumns + "\nL1|T1|Equity|-10|N/A|", SideColumns + "\nR1|T1|Equity|-10|-10|");

        Assert.DoesNotContain("Matched/Exact", Whole(result), StringComparer.Ordinal);
        Assert.Equal(1, result.Summary.Quarantined);
        Assert.Equal(["DecimalParse"], DiagnosticCodes(result, "side.resolve"), StringComparer.Ordinal);
    }

    // A12b. The same, with the column blank on the left.
    [Fact]
    public void A_listed_quantity_column_that_is_blank_is_blank_and_the_field_of_the_same_name_does_not_stand_in()
    {
        var result = Run(SideProfile(), SideColumns + "\nL1|T1|Equity|-10||", SideColumns + "\nR1|T1|Equity|-10|-10|");

        Assert.DoesNotContain("Matched/Exact", Whole(result), StringComparer.Ordinal);
        Assert.Equal(1, result.Summary.Quarantined);
        Assert.Equal(["UndeterminedSide"], DiagnosticCodes(result, "side.resolve"), StringComparer.Ordinal);
    }

    // A12c, the control. The column says +10 and the field says -10: the column wins, so the sides differ.
    [Fact]
    public void A_listed_quantity_column_decides_the_side_whatever_the_field_of_the_same_name_holds()
    {
        var result = Run(SideProfile(), SideColumns + "\nL1|T1|Equity|-10|10|", SideColumns + "\nR1|T1|Equity|-10|-10|");

        Assert.Equal("Break", Outcome(result, "Side"));
    }

    [Fact]
    public void A_listed_quantity_column_that_agrees_on_both_sides_matches()
    {
        var result = Run(SideProfile(), SideColumns + "\nL1|T1|Equity|-10|-10|", SideColumns + "\nR1|T1|Equity|-3|-10|");

        Assert.Equal(["Matched/Exact"], Whole(result), StringComparer.Ordinal);
    }

    // A12d. The code argument names the listed column Code, B on both sides. The left side also maps the field Code from B to S.
    // The plan says the argument reads the column, and so does the run: both sides are BUY.
    [Fact]
    public void A_listed_code_column_is_read_and_the_field_of_the_same_name_is_not()
    {
        string SideOf(string map) => SideText(
            [KeyRule, Symbol("Kind", "AssetClass"), Call("symbol.map", "\"from\": \"Code\", \"to\": \"Code\"" + map)],
            [Number("Qty", "Quantity")],
            [Call("side.resolve", "\"code\": \"Code\", \"quantity\": \"Qty\"")],
            []);
        var columns = Columns("Id|Ref|Kind|Qty|Code");
        var compiled = Compiled(Side2(columns, SideFields, SideOf(", \"map\": { \"B\": \"S\" }"), SideOf("")));

        var read = Reads(compiled, RecDiffy.Side.Left, "side.resolve").Reads!.Value.Single(entry => entry.Argument is "code");
        var result = Run(compiled, "Id|Ref|Kind|Qty|Code\nL1|T1|Equity|10|B", "Id|Ref|Kind|Qty|Code\nR1|T1|Equity|10|B");

        Assert.Equal(ReadSource.Column, read.Read.Source);
        Assert.Equal(["Matched/Exact"], Whole(result), StringComparer.Ordinal);
    }

    // A12e, the control. The perspective is the field Persp, DEALER on the left and INTERNAL on the right.
    [Fact]
    public void A_perspective_that_is_a_field_inverts_only_the_side_that_holds_the_inverting_value()
    {
        var side = SideText([KeyRule, Symbol("Flag", "Persp")], [Number("Net", "NetCash")], [CashCall], []);
        var columns = Columns("Id|Ref|Flag|Net");
        var result = Run(Compiled(Side2(columns, CashFields, side, side)), "Id|Ref|Flag|Net\nL1|T1|DEALER|100.00", "Id|Ref|Flag|Net\nR1|T1|INTERNAL|100.00");

        Assert.Equal("Break", Outcome(result, "NetCash"));
    }

    // A12f. Persp is never written, because the rule that writes it does not run. The source says DEALER on one side and INTERNAL
    // on the other, but the field is not established, so net cash is not known on either side.
    [Fact]
    public void A_perspective_that_was_never_written_makes_the_net_cash_unresolved()
    {
        var never = Call("symbol.map", "\"from\": \"Flag\", \"to\": \"Persp\"", Equal("Ref", "OTHER"));
        var side = SideText([KeyRule, never], [Number("Net", "NetCash")], [CashCall], []);
        var columns = Columns("Id|Ref|Flag|Net");
        var result = Run(Compiled(Side2(columns, CashFields, side, side)), "Id|Ref|Flag|Net\nL1|T1|DEALER|100.00", "Id|Ref|Flag|Net\nR1|T1|INTERNAL|100.00");

        Assert.Equal("Unresolved", Outcome(result, "NetCash"));
        Assert.DoesNotContain("Matched/Exact", Whole(result), StringComparer.Ordinal);
    }

    // M12h. Persp is unknown because the condition of the rule that writes it is unknown.
    [Fact]
    public void A_perspective_whose_writer_has_an_unknown_condition_makes_the_net_cash_unresolved()
    {
        var gate = Call("symbol.map", "\"from\": \"Flag\", \"to\": \"Gate\"", Equal("Ref", "OTHER"));
        var unknown = Call("symbol.map", "\"from\": \"Flag\", \"to\": \"Persp\"", Equal("Gate", "Y"));
        var side = SideText([KeyRule, gate, unknown], [Number("Net", "NetCash")], [CashCall], []);
        var columns = Columns("Id|Ref|Flag|Net");
        var result = Run(Compiled(Side2(columns, CashFields, side, side)), "Id|Ref|Flag|Net\nL1|T1|DEALER|100.00", "Id|Ref|Flag|Net\nR1|T1|INTERNAL|100.00");

        Assert.Equal("Unresolved", Outcome(result, "NetCash"));
        Assert.DoesNotContain("Matched/Exact", Whole(result), StringComparer.Ordinal);
    }

    // A12g. The perspective argument names the listed column Persp (D on the left, X on the right), and the field Persp holds
    // DEALER for D. The plan says the argument reads the column, and so does the run: neither cell is DEALER, so nothing is inverted.
    [Fact]
    public void A_listed_perspective_column_is_read_and_the_field_of_the_same_name_is_not()
    {
        var mapped = Call("symbol.map", "\"from\": \"Persp\", \"to\": \"Persp\", \"map\": { \"D\": \"DEALER\" }");
        var side = SideText([KeyRule, mapped], [Number("Net", "NetCash")], [CashCall], []);
        var columns = Columns("Id|Ref|Persp|Net");
        var compiled = Compiled(Side2(columns, CashFields, side, side));

        var read = Reads(compiled, RecDiffy.Side.Left, "cash.toPerspective").Reads!.Value.Single(entry => entry.Argument is "perspective");
        var result = Run(compiled, "Id|Ref|Persp|Net\nL1|T1|D|100.00", "Id|Ref|Persp|Net\nR1|T1|X|100.00");

        Assert.Equal(ReadSource.Column, read.Read.Source);
        Assert.Equal(["Matched/Exact"], Whole(result), StringComparer.Ordinal);
    }

    // A column that says DEALER inverts, and a column that is blank is a blank the source states: it is not the inverting value.
    [Fact]
    public void A_listed_perspective_column_inverts_on_the_inverting_value_and_a_blank_one_does_not()
    {
        var side = SideText([KeyRule], [Number("Net", "NetCash")], [CashCall], []);
        var columns = Columns("Id|Ref|Persp|Net");
        var compiled = Compiled(Side2(columns, CashFields, side, side));

        var inverted = Run(compiled, "Id|Ref|Persp|Net\nL1|T1|DEALER|100.00", "Id|Ref|Persp|Net\nR1|T1|INTERNAL|-100.00");
        var blank = Run(compiled, "Id|Ref|Persp|Net\nL1|T1||100.00", "Id|Ref|Persp|Net\nR1|T1||100.00");

        Assert.Equal(["Matched/Exact"], Whole(inverted), StringComparer.Ordinal);
        Assert.Equal(["Matched/Exact"], Whole(blank), StringComparer.Ordinal);
    }

    // The party rules. The LEI argument names the listed column Lei: the left file holds LEI-A there, and the field Lei, which
    // a rule mapped from the same column, holds LEI-B. The party is the one the column names.
    [Fact]
    public void A_listed_lei_column_is_read_and_the_field_of_the_same_name_is_not()
    {
        string[] fields = [KeyField, Field("Lei", "Symbol", "Identity"), Field("Counterparty", "Identifier", "Economic")];
        string SideOf(string map) => SideText(
            [KeyRule, Call("symbol.map", "\"from\": \"Lei\", \"to\": \"Lei\"" + map), Call("party.resolveLei", "\"from\": \"Lei\", \"to\": \"Counterparty\"")],
            [],
            [],
            []);
        var columns = Columns("Id|Ref|Lei");
        var compiled = Compiled(Side2(columns, fields, SideOf(", \"map\": { \"LEI-A\": \"LEI-B\" }"), SideOf("")));
        var reference = Parties(("LEI-A", "ACME"), ("LEI-B", "BETA"));

        var result = Run(compiled, "Id|Ref|Lei\nL1|T1|LEI-A", "Id|Ref|Lei\nR1|T1|LEI-A", reference);

        Assert.Equal(["Matched/Exact"], Whole(result), StringComparer.Ordinal);
    }

    // The alias is a fallback for a LEI the file does not state. A LEI that is not established is not a blank, so the alias does
    // not stand in for it: the counterparty stays unknown.
    [Fact]
    public void An_alias_does_not_fill_a_counterparty_whose_lei_is_not_established()
    {
        string[] fields = [KeyField, Field("LeiF", "Symbol", "Identity"), Field("Gate", "Symbol", "Identity"), Field("Counterparty", "Identifier", "Economic")];
        string SideOf(string lei) => SideText(
            [
                KeyRule,
                Call("symbol.map", "\"from\": \"Flag\", \"to\": \"Gate\"", Equal("Ref", "OTHER")),
                Call("symbol.map", "\"from\": \"Flag\", \"to\": \"LeiF\"", Equal("Gate", "Y")),
                Call("party.resolveLei", "\"from\": \"" + lei + "\", \"to\": \"Counterparty\""),
                Call("party.resolveAlias", "\"from\": \"Name\", \"to\": \"Counterparty\""),
            ],
            [],
            [],
            []);
        var columns = Columns("Id|Ref|Flag|Lei|Name");
        var compiled = Compiled(Side2(columns, fields, SideOf("LeiF"), SideOf("Lei")));
        var reference = Parties(("LEI-A", "ACME"));

        var result = Run(compiled, "Id|Ref|Flag|Lei|Name\nL1|T1|X||Acme Corp", "Id|Ref|Flag|Lei|Name\nR1|T1|X|LEI-A|Acme Corp", reference);

        Assert.Equal("Unresolved", Outcome(result, "Counterparty"));
    }

    // A blank LEI the file states is not an unknown: the alias fills the counterparty as it always did.
    [Fact]
    public void An_alias_fills_a_counterparty_whose_lei_the_file_states_blank()
    {
        string[] fields = [KeyField, Field("Counterparty", "Identifier", "Economic")];
        var side = SideText(
            [KeyRule, Call("party.resolveLei", "\"from\": \"Lei\", \"to\": \"Counterparty\""), Call("party.resolveAlias", "\"from\": \"Name\", \"to\": \"Counterparty\"")],
            [],
            [],
            []);
        var columns = Columns("Id|Ref|Lei|Name");
        var result = Run(Compiled(Side2(columns, fields, side, side)), "Id|Ref|Lei|Name\nL1|T1||Acme Corp", "Id|Ref|Lei|Name\nR1|T1|LEI-A|Acme Corp", Parties(("LEI-A", "ACME")));

        Assert.Equal(["Matched/Exact"], Whole(result), StringComparer.Ordinal);
    }

    private static ReferenceDataSet Parties(params (string Lei, string Code)[] parties) =>
        ReferenceDataSet.Create(
            "parties",
            new DateOnly(2025, 1, 1),
            "parties",
            parties.ToDictionary(party => party.Lei, party => party.Code, StringComparer.Ordinal),
            new Dictionary<string, string>(StringComparer.Ordinal) { ["Acme Corp"] = "ACME" },
            ImmutableDictionary<string, string>.Empty);
}
