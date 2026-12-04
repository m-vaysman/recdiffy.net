using System.Collections.Immutable;
using System.Globalization;
using RecDiffy.Results;
using RecDiffy.Rules;
using RecDiffy.RulePacks.Trading;
using static RecDiffy.Tests.SemanticsGroupAHarness;
using static RecDiffy.Tests.SemanticsGroupCVerdictHarness;

namespace RecDiffy.Tests;

// C7b. In format version 2, a number read from the source into a Decimal field with a declared scale must not lose a digit to
// rounding. 33.333 at scale 2 is refused as a bad number is: the row is Quarantined with a DecimalBeyondScale diagnostic that
// names the field and the source text, and its cell is empty (Unreadable). Trailing zeros lose nothing, so 33.330 is 33.33.
// Version 1 rounds silently, as it always did.
public class SemanticsGroupC7bTests
{
    private const string Header = "Id,Sym,Qty\n";

    private const string B5Left = Header + "L1,ABC,33.333\nL2,ABC,33.333\nL3,ABC,33.333";

    private const string B5Right = Header + "R1,ABC,99.999";

    private static string Profile(int version, int? scale = 2, string culture = "en-US") =>
        Document(
            version,
            [InstrumentField, Field("Quantity", "Decimal", "Economic", scale)],
            Side([InstrumentRule], [Number("Qty", "Quantity")]),
            Side([InstrumentRule], [Number("Qty", "Quantity")]),
            "Id,Sym,Qty",
            "{ \"id\": \"all\", \"route\": { \"rule\": \"route.all\" },\n    \"passes\": [ { \"id\": \"G1\", \"pass\": \"match.groupSum\", \"block\": [ \"Instrument\" ], \"conserve\": [ \"Quantity\" ], \"many\": \"left\" } ],\n    \"diff\": { \"fields\": { } } }")
            .Replace("\"culture\": \"en-US\"", "\"culture\": \"" + culture + "\"", StringComparison.Ordinal);

    private static CompiledProfile Compile(string json) =>
        Reconciler.Compile(ProfileDocument.Parse(json), TradingRulePack.AddTo(RuleRegistry.CreateCore()));

    private static IReconciliationResult Run(string json, string left, string right) =>
        Reconciler.Run(Compile(json), Source("left", Lines(left)), Source("right", Lines(right)), ReferenceDataSet.Empty);

    private static string[][] Lines(string table) =>
        [.. table.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Skip(1).Select(line => line.Split(','))];

    private static RecordSource Source(string name, string[][] rows) =>
        RecordSources.FromObjects(name, rows, new SourceMap<string[]>()
            .Text("Id", row => row[0])
            .Text("Sym", row => row[1])
            .Text("Qty", row => row[2]));

    private static string Alignments(IReconciliationResult result) =>
        string.Join(",", result.Entries.Select(entry => entry.Alignment.ToString()).Order(StringComparer.Ordinal));

    private static RowResult RowOf(IReconciliationResult result, string key) =>
        Assert.Single(result.Rows, row => row.Row.RowKey == key);

    private static (string, DiagnosticSeverity, string, string?, string?) Shape(Diagnostic diagnostic) =>
        (diagnostic.Code, diagnostic.Severity, diagnostic.RuleId, diagnostic.Field, diagnostic.RawText);

    // B5. 3 x 33.333 against 99.999 at scale 2.
    [Fact]
    public void B5_in_version_two_refuses_all_four_rows_and_matches_nothing()
    {
        var result = Run(Profile(2), B5Left, B5Right);

        Assert.Empty(result.Entries);
        Assert.Equal(4, result.Summary.Quarantined);
        Assert.Equal(0, result.Summary.Matched);
        Assert.All(result.Rows, row =>
        {
            Assert.Equal(Disposition.Quarantined, row.Disposition);
            Assert.Equal(InputValidity.Invalid, row.Validity);
            Assert.Null(row.EntryId);
        });
        Assert.Equal(("DecimalBeyondScale", DiagnosticSeverity.Invalid, "decimal.parse", "Quantity", "33.333"), Shape(Assert.Single(RowOf(result, "L2").Diagnostics)));
        Assert.Equal(("DecimalBeyondScale", DiagnosticSeverity.Invalid, "decimal.parse", "Quantity", "99.999"), Shape(Assert.Single(RowOf(result, "R1").Diagnostics)));
        Assert.Equal((new SideCounts(3, 0, 0, 0, 0, 0, 3, 0), new SideCounts(1, 0, 0, 0, 0, 0, 1, 0)), (result.Counts.Left, result.Counts.Right));
    }

    [Fact]
    public void B5_in_version_one_is_unchanged_nothing_matched_and_the_values_rounded()
    {
        var result = Run(Profile(1), B5Left, B5Right);

        Assert.Equal("LeftOnly,LeftOnly,LeftOnly,RightOnly", Alignments(result));
        Assert.Equal((0, 0), (result.Summary.Matched, result.Summary.Quarantined));
        Assert.All(result.Rows, row => Assert.Empty(row.Diagnostics));
    }

    [Fact]
    public void In_version_one_the_values_are_rounded_to_the_scale_so_three_rounded_thirds_match_their_rounded_sum()
    {
        var result = Run(Profile(1), B5Left, Header + "R1,ABC,99.99");

        var entry = Assert.Single(result.Entries);
        Assert.Equal((Alignment.Matched, FieldOutcome.Exact), (entry.Alignment, entry.Outcome));
    }

    [Fact]
    public void A_refusal_is_visible_where_a_decimal_that_cannot_be_read_is_visible_and_nowhere_else()
    {
        var beyond = Run(Profile(2), Header + "L1,ABC,33.333", Header + "R1,ABC,33.33");
        var unreadable = Run(Profile(2), Header + "L1,ABC,abc", Header + "R1,ABC,33.33");

        var refused = RowOf(beyond, "L1");
        var bad = RowOf(unreadable, "L1");
        Assert.Equal((bad.Disposition, bad.Validity, bad.EntryId), (refused.Disposition, refused.Validity, refused.EntryId));
        Assert.Equal("DecimalParse", Assert.Single(bad.Diagnostics).Code);
        Assert.Equal("DecimalBeyondScale", Assert.Single(refused.Diagnostics).Code);
        Assert.Equal((unreadable.Summary.Quarantined, unreadable.Entries.Length), (beyond.Summary.Quarantined, beyond.Entries.Length));
        Assert.Equal(Disposition.RightOnly, RowOf(beyond, "R1").Disposition);
    }

    [Fact]
    public void A_clean_row_beside_a_refused_row_is_unaffected()
    {
        var result = Run(Profile(2), Header + "L1,ABC,60.00\nL2,ABC,40.00\nL3,ABC,0.005", Header + "R1,ABC,100.00");

        var entry = Assert.Single(result.Entries);
        Assert.Equal((Alignment.Matched, FieldOutcome.Exact), (entry.Alignment, entry.Outcome));
        Assert.Equal(Disposition.Quarantined, RowOf(result, "L3").Disposition);
        Assert.Equal(Disposition.Matched, RowOf(result, "L1").Disposition);
        Assert.Equal(1, result.Summary.Quarantined);
    }

    // The cell, through the registered rule.
    private static RowContext Apply(bool version2, int scale, object? raw, string culture = "")
    {
        var call = new RuleCall(
            "decimal.parse",
            null,
            ImmutableDictionary<string, string>.Empty.Add("from", "Qty").Add("to", "Quantity"),
            ImmutableDictionary<string, IReadOnlyList<string>>.Empty,
            ImmutableDictionary<string, IReadOnlyDictionary<string, string>>.Empty);
        var schema = new FieldSchema([new FieldDeclaration("Quantity", FieldType.Decimal, FieldRole.Economic, scale)]);
        var settings = new RuleSettings(MidpointMode.ToEven, CultureInfo.GetCultureInfo(culture), true) { RefuseBeyondScale = version2 };
        var rule = RuleRegistry.CreateCore().TryGet("decimal.parse", out var registration)
            ? registration.CreateWithSettings(call, schema, settings)
            : throw new InvalidOperationException("decimal.parse is not registered.");
        var row = RowContext.Create("L1", Side.Left, new Dictionary<string, object?>(StringComparer.Ordinal) { ["Qty"] = raw });
        rule.Apply(ref row);
        return row;
    }

    [Fact]
    public void A_refused_cell_is_empty_and_unreadable_as_a_decimal_that_cannot_be_read_is()
    {
        var refused = Apply(true, 2, "33.333");
        var bad = Apply(true, 2, "abc");

        var cell = refused.Values["Quantity"];
        Assert.True(cell.IsNull);
        Assert.Equal(FieldType.Decimal, cell.Type);
        Assert.Equal(EmptyReason.Unreadable, cell.Reason);
        Assert.Equal(bad.Values["Quantity"].Reason, cell.Reason);
        Assert.Equal(("DecimalBeyondScale", DiagnosticSeverity.Invalid, "decimal.parse", "Quantity", "33.333"), Shape(Assert.Single(refused.Diagnostics)));
        Assert.Equal(("decimal.parse", "Quantity", "33.333", null), (refused.Traces[0].RuleId, refused.Traces[0].Field, refused.Traces[0].Raw, refused.Traces[0].Canonical));
    }

    [Theory]
    [InlineData("33.330", "33.33")]
    [InlineData("33.3300000", "33.33")]
    [InlineData("0.00", "0.00")]
    [InlineData("0.000", "0.00")]
    [InlineData("1", "1.00")]
    [InlineData("33.33", "33.33")]
    [InlineData("-33.330", "-33.33")]
    [InlineData("-0.10", "-0.10")]
    public void A_value_at_or_inside_the_scale_is_accepted_and_written_at_the_scale(string raw, string expected)
    {
        var row = Apply(true, 2, raw);

        Assert.Empty(row.Diagnostics);
        Assert.Equal(expected, row.Values["Quantity"].Number.ToString("0.00", CultureInfo.InvariantCulture));
        Assert.False(row.Values["Quantity"].IsNull);
    }

    [Theory]
    [InlineData("33.333")]
    [InlineData("33.331")]
    [InlineData("0.001")]
    [InlineData("0.005")]
    [InlineData("-33.333")]
    [InlineData("-0.001")]
    [InlineData("1.0000000000000000000001")]
    [InlineData("33.3350")]
    public void A_non_zero_digit_beyond_the_scale_is_refused_whatever_its_sign_or_size(string raw)
    {
        var row = Apply(true, 2, raw);

        Assert.Equal(("DecimalBeyondScale", DiagnosticSeverity.Invalid, "decimal.parse", "Quantity", raw), Shape(Assert.Single(row.Diagnostics)));
        Assert.True(row.Values["Quantity"].IsNull);
    }

    [Theory]
    [InlineData("5", true)]
    [InlineData("5.0", true)]
    [InlineData("5.000", true)]
    [InlineData("-5", true)]
    [InlineData("5.1", false)]
    [InlineData("0.5", false)]
    [InlineData("-0.5", false)]
    public void At_scale_zero_only_a_whole_number_is_accepted(string raw, bool accepted)
    {
        var row = Apply(true, 0, raw);

        Assert.Equal(accepted, row.Diagnostics.Count is 0);
        Assert.Equal(accepted, row.Values["Quantity"].IsNull is false);
    }

    [Fact]
    public void A_decimal_the_source_hands_over_is_checked_like_text()
    {
        Assert.Empty(Apply(true, 2, 33.33m).Diagnostics);
        Assert.Empty(Apply(true, 2, 33.330m).Diagnostics);
        Assert.Equal("DecimalBeyondScale", Assert.Single(Apply(true, 2, 33.333m).Diagnostics).Code);
    }

    [Fact]
    public void An_integer_the_source_hands_over_has_no_digits_to_lose()
    {
        Assert.Empty(Apply(true, 2, 7).Diagnostics);
        Assert.Empty(Apply(true, 2, 7L).Diagnostics);
    }

    [Fact]
    public void A_blank_or_missing_source_is_not_a_refusal()
    {
        Assert.Empty(Apply(true, 2, "").Diagnostics);
        Assert.Empty(Apply(true, 2, null).Diagnostics);
    }

    [Fact]
    public void A_floating_point_source_is_still_a_float_value_refusal()
    {
        var row = Apply(true, 2, 33.333d);

        Assert.Equal("FloatValue", Assert.Single(row.Diagnostics).Code);
    }

    [Fact]
    public void Version_one_builds_the_rule_it_always_built_and_rounds_without_a_word()
    {
        var row = Apply(false, 2, "33.335");

        Assert.Empty(row.Diagnostics);
        Assert.Equal(33.34m, row.Values["Quantity"].Number);
    }

    [Fact]
    public void Version_two_builds_the_refusing_rule_and_version_one_the_original()
    {
        var call = new RuleCall(
            "decimal.parse",
            null,
            ImmutableDictionary<string, string>.Empty.Add("from", "Qty").Add("to", "Quantity"),
            ImmutableDictionary<string, IReadOnlyList<string>>.Empty,
            ImmutableDictionary<string, IReadOnlyDictionary<string, string>>.Empty);
        var schema = new FieldSchema([new FieldDeclaration("Quantity", FieldType.Decimal, FieldRole.Economic, 2)]);
        var registry = RuleRegistry.CreateCore();
        Assert.True(registry.TryGet("decimal.parse", out var registration));

        Assert.IsType<SourceDecimalRule>(registration.CreateWithSettings(call, schema, RuleSettings.Invariant(MidpointMode.ToEven)));
        Assert.IsType<SourceDecimalRule>(registration.CreateWithSettings(call, schema, RuleSettings.Invariant(MidpointMode.ToEven) with { RefuseBeyondScale = true }));
        Assert.Empty(Apply(false, 2, "33.333").Diagnostics);
        Assert.Equal("DecimalBeyondScale", Assert.Single(Apply(true, 2, "33.333").Diagnostics).Code);
    }

    [Fact]
    public void A_comma_decimal_culture_reads_its_own_separator_and_refuses_by_it()
    {
        Assert.Empty(Apply(true, 2, "33,33", "de-DE").Diagnostics);
        Assert.Empty(Apply(true, 2, "33,330", "de-DE").Diagnostics);
        var refused = Apply(true, 2, "33,333", "de-DE");
        Assert.Equal(("DecimalBeyondScale", "33,333"), (Assert.Single(refused.Diagnostics).Code, Assert.Single(refused.Diagnostics).RawText));
        Assert.Equal("DecimalParse", Assert.Single(Apply(true, 2, "33.33.3", "de-DE").Diagnostics).Code);
    }

    [Fact]
    public void A_whole_run_in_a_comma_culture_refuses_the_row_by_its_source_text()
    {
        var json = Profile(2, culture: "de-DE");
        var result = Reconciler.Run(
            Compile(json),
            Source("left", [["L1", "ABC", "33,33"], ["L2", "ABC", "66,670"], ["L3", "ABC", "0,005"]]),
            Source("right", [["R1", "ABC", "100,00"]]),
            ReferenceDataSet.Empty);

        var entry = Assert.Single(result.Entries);
        Assert.Equal(Alignment.Matched, entry.Alignment);
        Assert.Equal(("DecimalBeyondScale", "0,005"), (Assert.Single(RowOf(result, "L3").Diagnostics).Code, Assert.Single(RowOf(result, "L3").Diagnostics).RawText));
        Assert.Equal(1, result.Summary.Quarantined);
    }

    [Fact]
    public void The_check_does_not_depend_on_the_machines_culture()
    {
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            var row = Apply(true, 2, "33.333", "en-US");

            Assert.Equal("DecimalBeyondScale", Assert.Single(row.Diagnostics).Code);
            Assert.Empty(Apply(true, 2, "33.33", "en-US").Diagnostics);
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }
    }

    [Fact]
    public void A_midpoint_never_rescues_a_value_that_would_round()
    {
        Assert.Equal("DecimalBeyondScale", Assert.Single(Apply(true, 2, "0.005").Diagnostics).Code);
        Assert.Equal("DecimalBeyondScale", Assert.Single(Apply(true, 2, "0.015").Diagnostics).Code);
        Assert.Equal("DecimalBeyondScale", Assert.Single(Apply(true, 2, "0.025").Diagnostics).Code);
    }

    // A Decimal field a rule writes needs a scale in version 2, so the check never meets a field without one.
    [Fact]
    public void A_decimal_field_with_no_scale_is_refused_at_compile_in_version_two_so_the_check_never_meets_one()
    {
        var failure = Assert.Throws<ProfileCompileException>(() => Compile(Profile(2, scale: null)));

        Assert.Contains(failure.Errors, error => error.Code is "MissingScale");
    }

    [Fact]
    public void A_decimal_field_with_no_scale_in_version_one_compiles_as_it_did()
    {
        Assert.Equal(1, Compile(Profile(1, scale: null)).FormatVersion);
    }

    [Fact]
    public void A_version_one_profile_hashes_and_compiles_as_before()
    {
        var one = Compile(Profile(1));
        var again = Compile(Profile(1));

        Assert.Equal(one.Hash, again.Hash, StringComparer.Ordinal);
        Assert.Equal(1, one.FormatVersion);
    }
}
