using System.Collections.Immutable;
using System.Globalization;
using RecDiffy.Rules;
using RecDiffy.RulePacks.Trading;

namespace RecDiffy.Tests;

// Issue 73, the trading rules that read a name, one rule and one row at a time. The rule is built as a format version 2 side
// builds it: with the columns the side lists, so each argument is a column or a field and nothing is decided per row. An
// argument that is a column reads that cell; one that is only a field reads the field's value and why it holds none.
public class Issue73TradingRuleInputTests
{
    private static readonly RuleRegistry Registry = TradingRulePack.AddTo(RuleRegistry.CreateCore());

    private static readonly FieldDeclaration[] Fields =
    [
        new("Quantity", FieldType.Decimal, FieldRole.Identity, 0),
        new("NetCash", FieldType.Decimal, FieldRole.Economic, 2),
        new("Code", FieldType.Symbol, FieldRole.Identity, 0),
        new("Persp", FieldType.Symbol, FieldRole.Identity, 0),
        new("AssetClass", FieldType.Symbol, FieldRole.Identity, 0),
        new("LeiF", FieldType.Symbol, FieldRole.Identity, 0),
        new("Counterparty", FieldType.Identifier, FieldRole.Economic, 0),
    ];

    private static INormalizationRule Build(string ruleId, string[] columns, params (string Name, string Value)[] strings)
    {
        var call = new RuleCall(
            ruleId,
            null,
            strings.ToImmutableDictionary(pair => pair.Name, pair => pair.Value, StringComparer.Ordinal),
            ImmutableDictionary<string, IReadOnlyList<string>>.Empty,
            ImmutableDictionary<string, IReadOnlyDictionary<string, string>>.Empty);
        var settings = new RuleSettings(MidpointMode.ToEven, CultureInfo.InvariantCulture, StrictDateFormats: true) { RefuseBeyondScale = true, Columns = columns.ToHashSet(StringComparer.Ordinal) };
        return Registry.TryGet(ruleId, out var registration)
            ? registration.CreateWithSettings(call, new FieldSchema(Fields), settings)
            : throw new InvalidOperationException(ruleId + " is not registered.");
    }

    private static RowContext Apply(INormalizationRule rule, RowContext row)
    {
        var next = row;
        rule.Apply(ref next);
        return next;
    }

    private static RowContext Row(params (string Column, object? Value)[] cells) =>
        RowContext.Create("L1", Side.Left, cells.ToDictionary(cell => cell.Column, cell => cell.Value, StringComparer.Ordinal)) with { Reference = Parties() };

    private static ReferenceDataSet Parties() =>
        ReferenceDataSet.Create(
            "parties",
            new DateOnly(2025, 1, 1),
            "parties",
            new Dictionary<string, string>(StringComparer.Ordinal) { ["LEI-A"] = "ACME", ["LEI-B"] = "BETA" },
            new Dictionary<string, string>(StringComparer.Ordinal) { ["Acme Corp"] = "ACME" },
            ImmutableDictionary<string, string>.Empty);

    private static RowContext WithSymbol(RowContext row, string field, string value)
    {
        var (pool, id) = row.Pool.InternSymbol(value);
        return row.WithPool(pool).Write(field, CanonicalCell.FromInterned(FieldType.Symbol, id), "seed", null, value);
    }

    private static RowContext WithNumber(RowContext row, string field, decimal value) =>
        row.Write(field, CanonicalCell.FromDecimal(value), "seed", null, null);

    private static RowContext WithEmpty(RowContext row, string field, FieldType type, EmptyReason reason) =>
        row.Write(field, CanonicalCell.Null(type, reason), "seed", null, null);

    private static void AssertUnknown(RowContext row, string field, EmptyReason reason)
    {
        Assert.True(row.Values[field].IsNull);
        Assert.Equal(reason, row.EmptyReasonOf(field));
    }

    private static string[] Codes(RowContext row) => [.. row.Diagnostics.Select(diagnostic => diagnostic.Code)];

    // side.resolve

    [Fact]
    public void Side_resolve_reads_a_listed_code_column_and_not_the_field_of_the_same_name()
    {
        var rule = Build("side.resolve", ["Code", "Qty"], ("code", "Code"), ("quantity", "Qty"));

        var row = Apply(rule, WithSymbol(Row(("Code", "B"), ("Qty", "5")), "Code", "S"));

        Assert.Equal("BUY", row.Display("Side"));
    }

    [Fact]
    public void Side_resolve_takes_a_blank_code_column_as_no_code_and_decides_from_the_quantity()
    {
        var rule = Build("side.resolve", ["Code", "Qty"], ("code", "Code"), ("quantity", "Qty"));

        var row = Apply(rule, WithSymbol(WithSymbol(Row(("Code", null), ("Qty", "-5")), "Code", "B"), "AssetClass", "Equity"));

        Assert.Equal("SELL", row.Display("Side"));
    }

    [Fact]
    public void Side_resolve_reads_a_code_that_is_only_a_field_as_the_field()
    {
        var rule = Build("side.resolve", ["Qty"], ("code", "Code"), ("quantity", "Qty"));

        var row = Apply(rule, WithSymbol(WithSymbol(Row(("Qty", "5")), "Code", "B"), "AssetClass", "Equity"));

        Assert.Equal("BUY", row.Display("Side"));
    }

    [Theory]
    [InlineData(EmptyReason.ConditionUnknown)]
    [InlineData(EmptyReason.NeverWritten)]
    [InlineData(EmptyReason.ErasedByRule)]
    [InlineData(EmptyReason.Unreadable)]
    public void Side_resolve_writes_an_unknown_side_when_the_code_field_is_not_established(EmptyReason held)
    {
        var rule = Build("side.resolve", ["Qty"], ("code", "Code"), ("quantity", "Qty"));

        var row = Apply(rule, WithEmpty(Row(("Qty", "5")), "Code", FieldType.Symbol, held));

        AssertUnknown(row, "Side", EmptyReason.ConditionUnknown);
        Assert.Empty(row.Diagnostics);
    }

    [Fact]
    public void Side_resolve_writes_an_unknown_side_when_the_code_field_was_never_written()
    {
        var rule = Build("side.resolve", ["Qty"], ("code", "Code"), ("quantity", "Qty"));

        var row = Apply(rule, Row(("Qty", "5")));

        AssertUnknown(row, "Side", EmptyReason.ConditionUnknown);
        Assert.Empty(row.Diagnostics);
    }

    [Fact]
    public void Side_resolve_takes_a_code_field_the_source_states_blank_as_no_code()
    {
        var rule = Build("side.resolve", ["Qty"], ("code", "Code"), ("quantity", "Qty"));

        var row = Apply(rule, WithEmpty(WithSymbol(Row(("Qty", "5")), "AssetClass", "Equity"), "Code", FieldType.Symbol, EmptyReason.BlankInSource));

        Assert.Equal("BUY", row.Display("Side"));
    }

    [Fact]
    public void Side_resolve_writes_an_unknown_side_when_a_listed_column_is_missing_from_the_row()
    {
        var rule = Build("side.resolve", ["Code", "Qty"], ("code", "Code"), ("quantity", "Qty"));

        var row = Apply(rule, Row(("Qty", "5")));

        AssertUnknown(row, "Side", EmptyReason.ColumnAbsent);
    }

    [Theory]
    [InlineData("N/A", "DecimalParse")]
    [InlineData("12abc", "DecimalParse")]
    public void Side_resolve_diagnoses_an_unreadable_quantity_column_and_writes_an_unknown_side(string cell, string code)
    {
        var rule = Build("side.resolve", ["Code", "Qty"], ("code", "Code"), ("quantity", "Qty"));

        var row = Apply(rule, WithNumber(Row(("Code", null), ("Qty", cell)), "Qty", -10m));

        AssertUnknown(row, "Side", EmptyReason.Unreadable);
        var diagnostic = Assert.Single(row.Diagnostics);
        Assert.Equal((code, DiagnosticSeverity.Invalid, "side.resolve", "Side", cell), (diagnostic.Code, diagnostic.Severity, diagnostic.RuleId, diagnostic.Field, diagnostic.RawText));
    }

    [Fact]
    public void Side_resolve_refuses_a_floating_point_quantity_column()
    {
        var rule = Build("side.resolve", ["Code", "Qty"], ("code", "Code"), ("quantity", "Qty"));

        var row = Apply(rule, Row(("Code", null), ("Qty", 5.5d)));

        AssertUnknown(row, "Side", EmptyReason.Unreadable);
        Assert.Equal(["FloatValue"], Codes(row), StringComparer.Ordinal);
    }

    [Fact]
    public void Side_resolve_reads_a_blank_quantity_column_as_no_quantity_and_the_field_does_not_stand_in()
    {
        var rule = Build("side.resolve", ["Code", "Quantity"], ("code", "Code"), ("quantity", "Quantity"));

        var row = Apply(rule, WithNumber(Row(("Code", null), ("Quantity", null)), "Quantity", -10m));

        Assert.False(row.Values.ContainsKey("Side"));
        Assert.Equal(["UndeterminedSide"], Codes(row), StringComparer.Ordinal);
    }

    [Fact]
    public void Side_resolve_does_not_need_the_quantity_to_decide_a_sell_but_does_to_check_a_buy()
    {
        var rule = Build("side.resolve", ["Code"], ("code", "Code"), ("quantity", "Quantity"));
        var unknown = WithEmpty(Row(("Code", "S")), "Quantity", FieldType.Decimal, EmptyReason.ConditionUnknown);

        var sell = Apply(rule, unknown);
        var buy = Apply(rule, WithEmpty(Row(("Code", "B")), "Quantity", FieldType.Decimal, EmptyReason.ConditionUnknown));

        Assert.Equal("SELL", sell.Display("Side"));
        AssertUnknown(buy, "Side", EmptyReason.ConditionUnknown);
        Assert.Empty(buy.Diagnostics);
    }

    [Fact]
    public void Side_resolve_needs_the_asset_class_only_when_the_sign_of_the_quantity_decides()
    {
        var rule = Build("side.resolve", ["Code", "Qty"], ("code", "Code"), ("quantity", "Qty"));
        var unknownAsset = WithEmpty(Row(("Code", null), ("Qty", "5")), "AssetClass", FieldType.Symbol, EmptyReason.ConditionUnknown);

        var fromSign = Apply(rule, unknownAsset);
        var fromCode = Apply(rule, WithEmpty(Row(("Code", "B"), ("Qty", "5")), "AssetClass", FieldType.Symbol, EmptyReason.ConditionUnknown));

        AssertUnknown(fromSign, "Side", EmptyReason.ConditionUnknown);
        Assert.Equal("BUY", fromCode.Display("Side"));
    }

    [Fact]
    public void Side_resolve_writes_an_unknown_side_when_the_perspective_that_may_flip_it_is_not_established()
    {
        var rule = Build("side.resolve", ["Code", "Qty", "Persp"], ("code", "Code"), ("quantity", "Qty"), ("invertWhen", "DEALER"), ("perspective", "Persp"));
        var inverted = Apply(rule, WithSymbol(Row(("Code", "B"), ("Qty", "5"), ("Persp", "DEALER")), "Persp", "INTERNAL"));
        var absent = Apply(rule, Row(("Code", "B"), ("Qty", "5")));

        Assert.Equal("SELL", inverted.Display("Side"));
        AssertUnknown(absent, "Side", EmptyReason.ColumnAbsent);
    }

    [Fact]
    public void Side_resolve_reads_a_perspective_that_is_only_a_field_as_the_field_and_a_blank_one_does_not_invert()
    {
        var rule = Build("side.resolve", ["Code", "Qty"], ("code", "Code"), ("quantity", "Qty"), ("invertWhen", "DEALER"), ("perspective", "Persp"));
        var known = Row(("Code", "B"), ("Qty", "5"));

        var inverted = Apply(rule, WithSymbol(known, "Persp", "DEALER"));
        var blank = Apply(rule, WithEmpty(known, "Persp", FieldType.Symbol, EmptyReason.BlankInSource));
        var unknown = Apply(rule, WithEmpty(known, "Persp", FieldType.Symbol, EmptyReason.ConditionUnknown));

        Assert.Equal("SELL", inverted.Display("Side"));
        Assert.Equal("BUY", blank.Display("Side"));
        AssertUnknown(unknown, "Side", EmptyReason.ConditionUnknown);
    }

    [Fact]
    public void Side_resolve_does_not_read_a_perspective_when_the_call_gives_no_invertWhen()
    {
        var rule = Build("side.resolve", ["Code", "Qty"], ("code", "Code"), ("quantity", "Qty"));

        var row = Apply(rule, Row(("Code", "B"), ("Qty", "5")));

        Assert.Equal("BUY", row.Display("Side"));
    }

    // cash.toPerspective

    [Fact]
    public void Cash_to_perspective_reads_a_listed_perspective_column_and_not_the_field_of_the_same_name()
    {
        var rule = Build("cash.toPerspective", ["Persp"], ("to", "NetCash"), ("perspective", "Persp"), ("invertWhen", "DEALER"));
        var row = WithNumber(WithSymbol(Row(("Persp", "DEALER")), "Persp", "INTERNAL"), "NetCash", 100m);

        var inverted = Apply(rule, row);
        var kept = Apply(rule, WithNumber(WithSymbol(Row(("Persp", "INTERNAL")), "Persp", "DEALER"), "NetCash", 100m));

        Assert.Equal(-100m, inverted.Values["NetCash"].Number);
        Assert.Equal(100m, kept.Values["NetCash"].Number);
    }

    [Fact]
    public void Cash_to_perspective_does_not_invert_on_a_blank_perspective_column()
    {
        var rule = Build("cash.toPerspective", ["Persp"], ("to", "NetCash"), ("perspective", "Persp"), ("invertWhen", "DEALER"));
        var row = WithNumber(WithSymbol(Row(("Persp", null)), "Persp", "DEALER"), "NetCash", 100m);

        var result = Apply(rule, row);

        Assert.Same(row, result);
    }

    [Theory]
    [InlineData(EmptyReason.ConditionUnknown)]
    [InlineData(EmptyReason.NeverWritten)]
    [InlineData(EmptyReason.Unreadable)]
    public void Cash_to_perspective_writes_the_amount_as_unknown_when_the_perspective_field_is_not_established(EmptyReason held)
    {
        var rule = Build("cash.toPerspective", ["Net"], ("to", "NetCash"), ("perspective", "Persp"), ("invertWhen", "DEALER"));
        var row = WithNumber(WithEmpty(Row(("Net", "100")), "Persp", FieldType.Symbol, held), "NetCash", 100m);

        var result = Apply(rule, row);

        AssertUnknown(result, "NetCash", EmptyReason.ConditionUnknown);
    }

    [Fact]
    public void Cash_to_perspective_writes_the_amount_as_unknown_when_the_perspective_column_is_missing_from_the_row()
    {
        var rule = Build("cash.toPerspective", ["Persp"], ("to", "NetCash"), ("perspective", "Persp"), ("invertWhen", "DEALER"));

        var result = Apply(rule, WithNumber(Row(("Net", "100")), "NetCash", 100m));

        AssertUnknown(result, "NetCash", EmptyReason.ColumnAbsent);
    }

    [Fact]
    public void Cash_to_perspective_leaves_an_amount_that_holds_nothing_as_it_is_even_when_the_perspective_is_unknown()
    {
        var rule = Build("cash.toPerspective", ["Net"], ("to", "NetCash"), ("perspective", "Persp"), ("invertWhen", "DEALER"));
        var row = WithEmpty(Row(("Net", "100")), "NetCash", FieldType.Decimal, EmptyReason.BlankInSource);

        var result = Apply(rule, row);

        Assert.Same(row, result);
    }

    // party.resolveLei and party.resolveAlias

    [Fact]
    public void Party_lei_reads_a_listed_column_and_not_the_field_of_the_same_name()
    {
        var rule = Build("party.resolveLei", ["LeiF"], ("from", "LeiF"), ("to", "Counterparty"));

        var row = Apply(rule, WithSymbol(Row(("LeiF", "LEI-A")), "LeiF", "LEI-B"));

        Assert.Equal("ACME", row.Display("Counterparty"));
    }

    [Fact]
    public void Party_lei_reads_a_name_that_is_only_a_field_as_the_field()
    {
        var rule = Build("party.resolveLei", ["Name"], ("from", "LeiF"), ("to", "Counterparty"));

        var row = Apply(rule, WithSymbol(Row(("Name", "x")), "LeiF", "LEI-B"));

        Assert.Equal("BETA", row.Display("Counterparty"));
    }

    [Fact]
    public void Party_lei_writes_an_unknown_party_when_the_lei_is_not_established_and_nothing_when_the_source_states_it_blank()
    {
        var rule = Build("party.resolveLei", ["Name"], ("from", "LeiF"), ("to", "Counterparty"));

        var unknown = Apply(rule, WithEmpty(Row(("Name", "x")), "LeiF", FieldType.Symbol, EmptyReason.ConditionUnknown));
        var never = Apply(rule, Row(("Name", "x")));
        var blank = Apply(rule, WithEmpty(Row(("Name", "x")), "LeiF", FieldType.Symbol, EmptyReason.BlankInSource));

        AssertUnknown(unknown, "Counterparty", EmptyReason.ConditionUnknown);
        AssertUnknown(never, "Counterparty", EmptyReason.ConditionUnknown);
        Assert.False(blank.Values.ContainsKey("Counterparty"));
        Assert.Empty(unknown.Diagnostics);
    }

    [Fact]
    public void Party_lei_writes_an_unknown_party_when_a_listed_lei_column_is_missing_from_the_row()
    {
        var rule = Build("party.resolveLei", ["Lei"], ("from", "Lei"), ("to", "Counterparty"));

        var row = Apply(rule, Row(("Name", "x")));

        AssertUnknown(row, "Counterparty", EmptyReason.ColumnAbsent);
    }

    [Fact]
    public void Party_lei_still_diagnoses_a_lei_that_is_not_in_the_reference_data()
    {
        var rule = Build("party.resolveLei", ["Lei"], ("from", "Lei"), ("to", "Counterparty"));

        var row = Apply(rule, Row(("Lei", "LEI-Z")));

        Assert.Equal(["UnknownParty"], Codes(row), StringComparer.Ordinal);
        Assert.False(row.Values.ContainsKey("Counterparty"));
    }

    [Fact]
    public void Party_alias_fills_a_counterparty_that_was_never_written_or_is_blank_and_not_one_that_is_unknown()
    {
        var rule = Build("party.resolveAlias", ["Name"], ("from", "Name"), ("to", "Counterparty"));
        var start = Row(("Name", "Acme Corp"));

        var fresh = Apply(rule, start);
        var blank = Apply(rule, WithEmpty(start, "Counterparty", FieldType.Identifier, EmptyReason.BlankInSource));
        var unknown = Apply(rule, WithEmpty(start, "Counterparty", FieldType.Identifier, EmptyReason.ConditionUnknown));

        Assert.Equal("ACME", fresh.Display("Counterparty"));
        Assert.Equal("ACME", blank.Display("Counterparty"));
        AssertUnknown(unknown, "Counterparty", EmptyReason.ConditionUnknown);
    }

    [Fact]
    public void Party_alias_reads_a_listed_column_and_writes_an_unknown_party_when_the_alias_is_not_established()
    {
        var rule = Build("party.resolveAlias", ["Name"], ("from", "Name"), ("to", "Counterparty"));

        var absent = Apply(rule, Row(("Other", "x")));
        var blank = Apply(rule, Row(("Name", " ")));

        AssertUnknown(absent, "Counterparty", EmptyReason.ColumnAbsent);
        Assert.False(blank.Values.ContainsKey("Counterparty"));
    }

    [Fact]
    public void Party_alias_does_not_replace_a_counterparty_that_holds_a_party()
    {
        var rule = Build("party.resolveAlias", ["Name"], ("from", "Name"), ("to", "Counterparty"));
        var lei = Apply(Build("party.resolveLei", ["Lei"], ("from", "Lei"), ("to", "Counterparty")), Row(("Lei", "LEI-B"), ("Name", "Acme Corp")));

        var row = Apply(rule, lei);

        Assert.Equal("BETA", row.Display("Counterparty"));
    }
}
