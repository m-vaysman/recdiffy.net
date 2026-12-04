using System.Collections.Immutable;
using System.Globalization;
using RecDiffy.Results;
using RecDiffy.Rules;
using RecDiffy.RulePacks.Trading;
using static RecDiffy.Tests.Issue73ReadContractTests;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// Issue 73, what "open" means. A documented default, a fallback or an alias fills a field only when the row holds no cell for it,
// or the cell is a blank the source states. A cell that a rule wrote as empty is a field the rule tried to write and could not
// establish, whatever reason it carries, EmptyReason.NeverWritten included: nothing fills it, and what is derived from it is
// unknown. These are the cases PA1, PA6 and E12g (party rules) and F5 (fees.inferFromNet) of the reviews, run through a
// compiled profile and the public API, and the rule at the unit level. Every profile declares a culture.
public class Issue73OpenInputTests
{
    private const string PartyColumns = "Id|Ref|Flag|Lei|Name";

    private static readonly string[] PartyFields =
    [
        KeyField,
        Field("Counterparty", "Identifier", "Economic"),
        Field("LeiF", "Symbol", "Identity"),
        Field("NameF", "Symbol", "Identity"),
        Field("Gate", "Symbol", "Identity"),
    ];

    private static readonly string Never = Equal("Ref", "OTHER");

    private static string Lei(string from) => Call("party.resolveLei", "\"from\": \"" + from + "\", \"to\": \"Counterparty\"");

    private static string Alias(string from) => Call("party.resolveAlias", "\"from\": \"" + from + "\", \"to\": \"Counterparty\"");

    private static string Mapped(string from, string to, string? when = null) => Call("symbol.map", "\"from\": \"" + from + "\", \"to\": \"" + to + "\"", when);

    private static string Identify(params string[] rules) => SideText([KeyRule, .. rules], [], [], []);

    private static string PartyRow(string id, string lei, string name) => PartyColumns + "\n" + id + "|T1|X|" + lei + "|" + name;

    private static RecordSource Table(string side, string table)
    {
        var lines = table.Split('\n');
        var columns = lines[0].Split('|');
        var rows = lines.Skip(1)
            .Select(line => columns.Zip(line.Split('|')).ToDictionary(pair => pair.First, pair => pair.Second.Length == 0 ? null : pair.Second, StringComparer.Ordinal))
            .ToArray();
        return RecordSources.FromObjects(side, rows, columns.Aggregate(new SourceMap<Dictionary<string, string?>>(), (map, column) => map.Text(column, row => row.GetValueOrDefault(column))));
    }

    private static ReferenceDataSet Parties() =>
        ReferenceDataSet.Create(
            "parties",
            new DateOnly(2025, 1, 1),
            "parties",
            new Dictionary<string, string>(StringComparer.Ordinal) { ["LEI-A"] = "ACME", ["LEI-B"] = "BETA" },
            new Dictionary<string, string>(StringComparer.Ordinal) { ["Acme Corp"] = "ACME", ["Beta Inc"] = "BETA" },
            ImmutableDictionary<string, string>.Empty);

    private static IReconciliationResult RunParties(string left, string right, string leftRow, string rightRow)
    {
        var json = Profile(2, PartyColumns.Split('|'), PartyColumns.Split('|'), PartyFields, left, right, OnePath.Replace("@DIFF@", "", StringComparison.Ordinal));
        var compiled = Reconciler.Compile(ProfileDocument.Parse(json), TradingRulePack.AddTo(RuleRegistry.CreateCore()));
        return Reconciler.Run(compiled, Table("left", leftRow), Table("right", rightRow), Parties());
    }

    private static string Outcome(IReconciliationResult result, string field) =>
        result.Entries.SelectMany(entry => entry.Diffs).Where(diff => diff.Field.Name == field).Select(diff => diff.Outcome.ToString()).SingleOrDefault() ?? "none";

    private static string[] Whole(IReconciliationResult result) =>
        [.. result.Entries.Select(entry => entry.Alignment + "/" + entry.Outcome)];

    private static readonly string RightLei = Identify(Lei("Lei"), Alias("Name"));

    // PA1 and E12g. The left LEI field was never written (its rule's condition is false), although the file says LEI-B. The LEI rule
    // writes the party as unknown, and the alias does not stand in for it: the right side says ACME, the left must not.
    [Fact]
    public void An_alias_does_not_fill_a_party_when_the_lei_field_was_never_written()
    {
        var left = Identify(Mapped("Lei", "LeiF", Never), Lei("LeiF"), Alias("Name"));

        var result = RunParties(left, RightLei, PartyRow("L1", "LEI-B", "Acme Corp"), PartyRow("R1", "LEI-A", ""));

        Assert.Equal("Unresolved", Outcome(result, "Counterparty"));
        Assert.DoesNotContain("Matched/Exact", Whole(result), StringComparer.Ordinal);
    }

    // PA6. The first alias reads a name field that was never written and writes the party as unknown. The second alias, from a column
    // that says Acme Corp, does not fill what the first wrote as unknown.
    [Fact]
    public void A_second_alias_does_not_fill_a_party_the_first_alias_wrote_as_unknown()
    {
        var left = Identify(Mapped("Name", "NameF", Never), Alias("NameF"), Alias("Lei"));
        var right = Identify(Alias("Name"));

        var result = RunParties(left, right, PartyRow("L1", "Acme Corp", "Beta Inc"), PartyRow("R1", "", "Acme Corp"));

        Assert.Equal("Unresolved", Outcome(result, "Counterparty"));
        Assert.DoesNotContain("Matched/Exact", Whole(result), StringComparer.Ordinal);
    }

    // The control of the same shape, with the field written but its rule's condition unknown: it was Unresolved before, and stays so.
    [Fact]
    public void An_alias_does_not_fill_a_party_when_the_lei_field_has_an_unknown_condition()
    {
        var gate = Mapped("Flag", "Gate", Never);
        var left = Identify(gate, Mapped("Lei", "LeiF", Equal("Gate", "Y")), Lei("LeiF"), Alias("Name"));

        var result = RunParties(left, RightLei, PartyRow("L1", "LEI-B", "Acme Corp"), PartyRow("R1", "LEI-A", ""));

        Assert.Equal("Unresolved", Outcome(result, "Counterparty"));
    }

    // The alias is for a LEI the file states blank.
    [Fact]
    public void An_alias_fills_a_party_when_the_lei_is_a_blank_the_file_states()
    {
        var left = Identify(Mapped("Lei", "LeiF"), Lei("LeiF"), Alias("Name"));

        var result = RunParties(left, RightLei, PartyRow("L1", "", "Acme Corp"), PartyRow("R1", "LEI-A", ""));

        Assert.Equal(["Matched/Exact"], Whole(result), StringComparer.Ordinal);
    }

    // The alias is for a party no rule wrote.
    [Fact]
    public void An_alias_fills_a_party_when_no_rule_wrote_it()
    {
        var left = Identify(Alias("Name"));

        var result = RunParties(left, RightLei, PartyRow("L1", "", "Acme Corp"), PartyRow("R1", "LEI-A", ""));

        Assert.Equal(["Matched/Exact"], Whole(result), StringComparer.Ordinal);
    }

    // The alias fills a party the LEI rule did not write because no LEI rule ran on the row.
    [Fact]
    public void An_alias_fills_a_party_when_the_lei_rule_did_not_run_on_the_row()
    {
        var left = Identify(Call("party.resolveLei", "\"from\": \"Lei\", \"to\": \"Counterparty\"", Never), Alias("Name"));

        var result = RunParties(left, RightLei, PartyRow("L1", "LEI-B", "Acme Corp"), PartyRow("R1", "LEI-A", ""));

        Assert.Equal(["Matched/Exact"], Whole(result), StringComparer.Ordinal);
    }

    private static readonly FieldDeclaration[] UnitFields =
    [
        new("Counterparty", FieldType.Identifier, FieldRole.Economic, 0),
        new("LeiF", FieldType.Symbol, FieldRole.Identity, 0),
    ];

    private static INormalizationRule BuildAlias(string[] columns)
    {
        var call = new RuleCall(
            "party.resolveAlias",
            null,
            ImmutableDictionary<string, string>.Empty.Add("from", "Name").Add("to", "Counterparty"),
            ImmutableDictionary<string, IReadOnlyList<string>>.Empty,
            ImmutableDictionary<string, IReadOnlyDictionary<string, string>>.Empty);
        var settings = new RuleSettings(MidpointMode.ToEven, CultureInfo.InvariantCulture, StrictDateFormats: true) { RefuseBeyondScale = true, Columns = columns.ToHashSet(StringComparer.Ordinal) };
        return TradingRulePack.AddTo(RuleRegistry.CreateCore()).TryGet("party.resolveAlias", out var registration)
            ? registration.CreateWithSettings(call, new FieldSchema(UnitFields), settings)
            : throw new InvalidOperationException("party.resolveAlias is not registered.");
    }

    private static RowContext AliasRow() =>
        RowContext.Create("L1", Side.Left, new Dictionary<string, object?>(StringComparer.Ordinal) { ["Name"] = "Acme Corp" }) with { Reference = Parties() };

    // The reason a cell carries is the input's own, and does not decide whether anything fills it: only a blank the source states
    // is open. Every other reason, NeverWritten among them, is an unknown that stays unknown.
    [Theory]
    [InlineData(EmptyReason.NeverWritten)]
    [InlineData(EmptyReason.ConditionUnknown)]
    [InlineData(EmptyReason.ErasedByRule)]
    [InlineData(EmptyReason.Unreadable)]
    [InlineData(EmptyReason.ColumnAbsent)]
    [InlineData(EmptyReason.MembersDisagree)]
    [InlineData(EmptyReason.IncompleteSum)]
    [InlineData(EmptyReason.Overflow)]
    public void An_alias_does_not_fill_a_party_cell_a_rule_wrote_empty_whatever_the_reason(EmptyReason reason)
    {
        var rule = BuildAlias(["Name"]);
        var next = AliasRow().Write("Counterparty", CanonicalCell.Null(FieldType.Identifier, reason), "seed", null, null);
        rule.Apply(ref next);

        Assert.True(next.Values["Counterparty"].IsNull);
        Assert.Equal(reason, next.EmptyReasonOf("Counterparty"));
    }

    [Fact]
    public void An_alias_fills_a_party_cell_that_is_a_stated_blank_and_a_party_no_rule_wrote()
    {
        var rule = BuildAlias(["Name"]);
        var blank = AliasRow().Write("Counterparty", CanonicalCell.Null(FieldType.Identifier, EmptyReason.BlankInSource), "seed", null, null);
        var fresh = AliasRow();

        rule.Apply(ref blank);
        rule.Apply(ref fresh);

        Assert.Equal("ACME", blank.Display("Counterparty"));
        Assert.Equal("ACME", fresh.Display("Counterparty"));
    }
}
