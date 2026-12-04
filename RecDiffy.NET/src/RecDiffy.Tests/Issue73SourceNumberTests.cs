using System.Globalization;
using RecDiffy.Results;
using RecDiffy.Rules;
using static RecDiffy.Tests.Issue73ReadContractTests;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// Issue 73, source numbers. In a profile of format version 2 a number the source states is never rounded away and a column
// the profile reads is never replaced by something else. One step, "fit a source-stated number to the field's scale", is
// applied to the exact result of the rule's declared conversion (the factor, the absolute value, the 32nds arithmetic) by
// decimal.parse, decimal.scale, quantity.absolute and price.from32nds. A non-zero digit beyond the scale quarantines the row
// with DecimalBeyondScale. Every profile declares a culture, and every number is the text of a file.
public class Issue73SourceNumberTests
{
    private static readonly string[] QuantityColumns = ["Id", "Ref", "Qty"];

    private static (string[] Parse, string[] Derive) Reading(string rule) =>
        rule switch
        {
            "decimal.parse" => ([Number("Qty", "Quantity")], []),
            "decimal.scale" => ([Call("decimal.scale", "\"from\": \"Qty\", \"to\": \"Quantity\", \"factor\": \"1\"")], []),
            _ => ([], [Call("quantity.absolute", "\"from\": \"Qty\", \"to\": \"Quantity\"")]),
        };

    private static string QuantityProfile(int version, string rule, int scale, string culture = "en-US", string diff = "") =>
        Profile(
            version,
            QuantityColumns,
            [KeyField, Field("Quantity", "Decimal", "Economic", scale)],
            SideText([KeyRule], Reading(rule).Parse, Reading(rule).Derive, []),
            diff)
            .Replace("\"culture\": \"en-US\"", "\"culture\": \"" + culture + "\"", StringComparison.Ordinal);

    private static RowContext Apply(CompiledProfile profile, params (string Column, object? Value)[] cells) =>
        profile.LeftRules.Aggregate(
            RowContext.Create("L1", Side.Left, cells.ToDictionary(cell => cell.Column, cell => cell.Value, StringComparer.Ordinal)),
            (row, compiled) =>
            {
                var next = row;
                compiled.Rule.Apply(ref next);
                return next;
            });

    private static RowContext Apply(string json, params (string Column, object? Value)[] cells) => Apply(Compile(json), cells);

    private static RowContext Quantity(int version, string rule, int scale, object? text, string culture = "en-US") =>
        Apply(QuantityProfile(version, rule, scale, culture), ("Ref", "T1"), ("Qty", text));

    private static (string Code, DiagnosticSeverity Severity, string RuleId, string? Field, string? RawText) Shape(Diagnostic diagnostic) =>
        (diagnostic.Code, diagnostic.Severity, diagnostic.RuleId, diagnostic.Field, diagnostic.RawText);

    private static void AssertRefused(RowContext row, string ruleId, string field, string rawText)
    {
        Assert.Equal(("DecimalBeyondScale", DiagnosticSeverity.Invalid, ruleId, field, rawText), Shape(Assert.Single(row.Diagnostics)));
        Assert.True(row.Values[field].IsNull);
        Assert.Equal(EmptyReason.Unreadable, row.EmptyReasonOf(field));
    }

    // The reviewer's precision table: 33.333 against a field of two decimals, through the three rules that read a number.
    [Theory]
    [InlineData("decimal.parse", "33.333")]
    [InlineData("decimal.parse", "-33.333")]
    [InlineData("decimal.scale", "33.333")]
    [InlineData("decimal.scale", "-33.333")]
    [InlineData("quantity.absolute", "33.333")]
    [InlineData("quantity.absolute", "-33.333")]
    public void A_digit_beyond_the_scale_quarantines_the_row_for_every_rule_that_reads_a_number(string rule, string text)
    {
        var row = Quantity(2, rule, 2, text);

        AssertRefused(row, rule, "Quantity", text);
    }

    [Theory]
    [InlineData("decimal.parse")]
    [InlineData("decimal.scale")]
    [InlineData("quantity.absolute")]
    public void A_german_decimal_comma_is_refused_by_its_own_spelling_and_accepted_when_the_extra_digit_is_a_zero(string rule)
    {
        AssertRefused(Quantity(2, rule, 2, "33,333", "de-DE"), rule, "Quantity", "33,333");
        AssertRefused(Quantity(2, rule, 2, "-33,333", "de-DE"), rule, "Quantity", "-33,333");

        var trailing = Quantity(2, rule, 2, "33,330", "de-DE");
        Assert.Empty(trailing.Diagnostics);
        Assert.Equal(33.33m, trailing.Values["Quantity"].Number);
    }

    [Theory]
    [InlineData("decimal.parse", "33.330", "33.33")]
    [InlineData("decimal.scale", "33.330", "33.33")]
    [InlineData("quantity.absolute", "33.330", "33.33")]
    [InlineData("quantity.absolute", "-33.330", "33.33")]
    [InlineData("decimal.parse", "100.000", "100")]
    [InlineData("decimal.scale", "100.000", "100")]
    [InlineData("quantity.absolute", "100.000", "100")]
    [InlineData("decimal.parse", "33.33", "33.33")]
    [InlineData("quantity.absolute", "-0", "0")]
    public void Trailing_zeros_beyond_the_scale_lose_nothing_and_are_accepted(string rule, string text, string expected)
    {
        var row = Quantity(2, rule, 2, text);

        Assert.Empty(row.Diagnostics);
        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), row.Values["Quantity"].Number);
    }

    // The number is tested after the declared conversion, not as the source wrote it.
    [Fact]
    public void A_factor_is_applied_before_the_scale_is_tested_so_a_tenth_of_a_thousand_at_scale_zero_is_a_hundred()
    {
        var row = Apply(
            Profile(2, QuantityColumns, [KeyField, Field("Quantity", "Decimal", "Economic", 0)], SideText([KeyRule], [Call("decimal.scale", "\"from\": \"Qty\", \"to\": \"Quantity\", \"factor\": \"1000\"")], [], [])),
            ("Ref", "T1"),
            ("Qty", "0.1"));

        Assert.Empty(row.Diagnostics);
        Assert.Equal(100m, row.Values["Quantity"].Number);
    }

    [Fact]
    public void A_factor_that_creates_a_digit_beyond_the_scale_is_refused_though_the_source_has_no_decimals()
    {
        var json = Profile(2, QuantityColumns, [KeyField, Field("Quantity", "Decimal", "Economic", 2)], SideText([KeyRule], [Call("decimal.scale", "\"from\": \"Qty\", \"to\": \"Quantity\", \"factor\": \"0.001\"")], [], []));

        AssertRefused(Apply(json, ("Ref", "T1"), ("Qty", "12345")), "decimal.scale", "Quantity", "12345");

        var whole = Apply(json, ("Ref", "T1"), ("Qty", "12000"));
        Assert.Empty(whole.Diagnostics);
        Assert.Equal(12m, whole.Values["Quantity"].Number);
    }

    [Fact]
    public void In_format_1_a_factor_that_creates_a_digit_beyond_the_scale_rounds_as_it_always_did()
    {
        var json = Profile(1, QuantityColumns, [KeyField, Field("Quantity", "Decimal", "Economic", 2)], SideText([KeyRule], [Call("decimal.scale", "\"from\": \"Qty\", \"to\": \"Quantity\", \"factor\": \"0.001\"")], [], []));

        var row = Apply(json, ("Ref", "T1"), ("Qty", "12345"));

        Assert.Empty(row.Diagnostics);
        Assert.Equal(12.34m, row.Values["Quantity"].Number);
    }

    private static string PriceProfile(int version, int scale) =>
        Profile(
            version,
            QuantityColumns,
            [KeyField, Field("Price", "Decimal", "Economic", scale)],
            SideText([KeyRule], [Call("price.from32nds", "\"from\": \"Qty\", \"to\": \"Price\"")], [], []));

    [Fact]
    public void A_32nds_price_with_a_digit_beyond_the_scale_is_refused_and_one_that_fits_is_accepted()
    {
        AssertRefused(Apply(PriceProfile(2, 4), ("Ref", "T1"), ("Qty", "99-01")), "price.from32nds", "Price", "99-01");

        var fits = Apply(PriceProfile(2, 5), ("Ref", "T1"), ("Qty", "99-01"));
        Assert.Empty(fits.Diagnostics);
        Assert.Equal(99.03125m, fits.Values["Price"].Number);
    }

    [Fact]
    public void The_plus_sign_of_a_32nds_price_needs_a_sixth_decimal()
    {
        AssertRefused(Apply(PriceProfile(2, 5), ("Ref", "T1"), ("Qty", "99-01+")), "price.from32nds", "Price", "99-01+");

        var fits = Apply(PriceProfile(2, 6), ("Ref", "T1"), ("Qty", "99-01+"));
        Assert.Empty(fits.Diagnostics);
        Assert.Equal(99.046875m, fits.Values["Price"].Number);
    }

    [Fact]
    public void A_32nds_price_that_is_whole_at_the_scale_loses_nothing()
    {
        var row = Apply(PriceProfile(2, 0), ("Ref", "T1"), ("Qty", "99-00"));

        Assert.Empty(row.Diagnostics);
        Assert.Equal(99m, row.Values["Price"].Number);
    }

    [Fact]
    public void A_32nds_text_that_is_not_a_price_is_still_a_price_parse_and_a_blank_is_still_blank()
    {
        var bad = Apply(PriceProfile(2, 5), ("Ref", "T1"), ("Qty", "abc"));
        Assert.Equal(("PriceParse", "price.from32nds", "abc"), (Assert.Single(bad.Diagnostics).Code, Assert.Single(bad.Diagnostics).RuleId, Assert.Single(bad.Diagnostics).RawText));

        var blank = Apply(PriceProfile(2, 5), ("Ref", "T1"), ("Qty", null));
        Assert.Empty(blank.Diagnostics);
        Assert.Equal(EmptyReason.BlankInSource, blank.EmptyReasonOf("Price"));
    }

    [Fact]
    public void In_format_1_a_32nds_price_rounds_to_the_scale_as_it_always_did()
    {
        var row = Apply(PriceProfile(1, 4), ("Ref", "T1"), ("Qty", "99-01"));

        Assert.Empty(row.Diagnostics);
        Assert.Equal(99.0312m, row.Values["Price"].Number);
    }

    // A column the rule reads from the source is read from the source and nothing else. Columns: Qty, and Quantity, which is
    // also the name of a declared field that decimal.parse fills from Qty.
    private static string AbsoluteOfColumnProfile(int version) =>
        Profile(
            version,
            ["Id", "Ref", "Qty", "Quantity"],
            [KeyField, Field("Quantity", "Decimal", "Economic", 2), Field("Absolute", "Decimal", "Economic", 2)],
            SideText([KeyRule], [Number("Qty", "Quantity")], [Call("quantity.absolute", "\"from\": \"Quantity\", \"to\": \"Absolute\"")], []));

    [Fact]
    public void An_unreadable_value_in_a_listed_column_is_unreadable_and_diagnosed_and_the_field_of_that_name_does_not_replace_it()
    {
        var row = Apply(AbsoluteOfColumnProfile(2), ("Ref", "T1"), ("Qty", "5"), ("Quantity", "N/A"));

        Assert.Equal(5m, row.Values["Quantity"].Number);
        Assert.True(row.Values["Absolute"].IsNull);
        Assert.Equal(EmptyReason.Unreadable, row.EmptyReasonOf("Absolute"));
        Assert.Equal(("DecimalParse", DiagnosticSeverity.Invalid, "quantity.absolute", "Absolute", "N/A"), Shape(Assert.Single(row.Diagnostics)));
    }

    [Fact]
    public void A_floating_point_value_in_a_listed_column_is_refused_and_not_replaced()
    {
        var row = Apply(AbsoluteOfColumnProfile(2), ("Ref", "T1"), ("Qty", "5"), ("Quantity", 1.5d));

        Assert.True(row.Values["Absolute"].IsNull);
        Assert.Equal("FloatValue", Assert.Single(row.Diagnostics).Code);
    }

    [Fact]
    public void A_blank_in_a_listed_column_is_blank_and_the_field_of_that_name_does_not_replace_it()
    {
        var row = Apply(AbsoluteOfColumnProfile(2), ("Ref", "T1"), ("Qty", "5"), ("Quantity", null));

        Assert.Equal(5m, row.Values["Quantity"].Number);
        Assert.True(row.Values["Absolute"].IsNull);
        Assert.Equal(EmptyReason.BlankInSource, row.EmptyReasonOf("Absolute"));
        Assert.Empty(row.Diagnostics);
    }

    [Fact]
    public void A_readable_value_in_a_listed_column_is_its_absolute_value_whatever_the_field_of_that_name_holds()
    {
        var row = Apply(AbsoluteOfColumnProfile(2), ("Ref", "T1"), ("Qty", "5"), ("Quantity", "-7.5"));

        Assert.Empty(row.Diagnostics);
        Assert.Equal(7.5m, row.Values["Absolute"].Number);
    }

    [Fact]
    public void In_format_1_an_unreadable_or_blank_column_is_still_replaced_by_the_field_of_that_name()
    {
        var unreadable = Apply(AbsoluteOfColumnProfile(1), ("Ref", "T1"), ("Qty", "5"), ("Quantity", "N/A"));
        var blank = Apply(AbsoluteOfColumnProfile(1), ("Ref", "T1"), ("Qty", "5"), ("Quantity", null));

        Assert.Equal(5m, unreadable.Values["Absolute"].Number);
        Assert.Equal(5m, blank.Values["Absolute"].Number);
        Assert.Empty(unreadable.Diagnostics);
        Assert.Empty(blank.Diagnostics);
    }

    // A name that is only a field is read as the field an earlier rule wrote, whose value is already at its scale.
    private static string AbsoluteOfFieldProfile(int version, int signedScale = 2) =>
        Profile(
            version,
            QuantityColumns,
            [KeyField, Field("Signed", "Decimal", "Economic", signedScale), Field("Quantity", "Decimal", "Economic", 2)],
            SideText([KeyRule], [Number("Qty", "Signed")], [Call("quantity.absolute", "\"from\": \"Signed\", \"to\": \"Quantity\"")], []));

    [Theory]
    [InlineData("-7.50", "7.5")]
    [InlineData("7", "7")]
    [InlineData("-0.01", "0.01")]
    public void The_absolute_value_of_a_field_an_earlier_rule_wrote_works(string text, string expected)
    {
        var row = Apply(AbsoluteOfFieldProfile(2), ("Ref", "T1"), ("Qty", text));

        Assert.Empty(row.Diagnostics);
        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), row.Values["Quantity"].Number);
    }

    [Fact]
    public void A_field_that_holds_nothing_gives_a_field_that_holds_nothing_for_the_same_reason()
    {
        var unreadable = Apply(AbsoluteOfFieldProfile(2), ("Ref", "T1"), ("Qty", "N/A"));
        var blank = Apply(AbsoluteOfFieldProfile(2), ("Ref", "T1"), ("Qty", null));

        Assert.True(unreadable.Values["Quantity"].IsNull);
        Assert.Equal(EmptyReason.Unreadable, unreadable.EmptyReasonOf("Quantity"));
        Assert.Equal("DecimalParse", Assert.Single(unreadable.Diagnostics).Code);
        Assert.Equal("decimal.parse", Assert.Single(unreadable.Diagnostics).RuleId);
        Assert.True(blank.Values["Quantity"].IsNull);
        Assert.Equal(EmptyReason.BlankInSource, blank.EmptyReasonOf("Quantity"));
        Assert.Empty(blank.Diagnostics);
    }

    [Fact]
    public void The_absolute_value_of_a_field_is_fitted_to_the_scale_of_the_field_it_is_written_to()
    {
        var json = AbsoluteOfFieldProfile(2, signedScale: 4);

        AssertRefused(Apply(json, ("Ref", "T1"), ("Qty", "-1.2345")), "quantity.absolute", "Quantity", "-1.2345");

        var fits = Apply(json, ("Ref", "T1"), ("Qty", "-1.2300"));
        Assert.Empty(fits.Diagnostics);
        Assert.Equal(1.23m, fits.Values["Quantity"].Number);
    }

    // price.from32nds reads the column when the side lists it, and otherwise the field. Px is both a column and a text field.
    private static string PriceOfColumnProfile(int version) =>
        Profile(
            version,
            ["Id", "Ref", "Qty", "Px"],
            [KeyField, "{ \"name\": \"Px\", \"type\": \"Text\", \"role\": \"Identity\" }", Field("Price", "Decimal", "Economic", 5)],
            SideText([KeyRule, Call("text.copy", "\"from\": \"Qty\", \"to\": \"Px\"")], [Call("price.from32nds", "\"from\": \"Px\", \"to\": \"Price\"")], [], []));

    [Fact]
    public void A_32nds_price_reads_a_listed_column_and_never_the_field_of_that_name()
    {
        var read = Apply(PriceOfColumnProfile(2), ("Ref", "T1"), ("Qty", "100-00"), ("Px", "99-01"));
        Assert.Empty(read.Diagnostics);
        Assert.Equal(99.03125m, read.Values["Price"].Number);

        var blank = Apply(PriceOfColumnProfile(2), ("Ref", "T1"), ("Qty", "100-00"), ("Px", null));
        Assert.Empty(blank.Diagnostics);
        Assert.True(blank.Values["Price"].IsNull);
        Assert.Equal(EmptyReason.BlankInSource, blank.EmptyReasonOf("Price"));

        var bad = Apply(PriceOfColumnProfile(2), ("Ref", "T1"), ("Qty", "100-00"), ("Px", "N/A"));
        Assert.True(bad.Values["Price"].IsNull);
        Assert.Equal(("PriceParse", "N/A"), (Assert.Single(bad.Diagnostics).Code, Assert.Single(bad.Diagnostics).RawText));
    }

    [Fact]
    public void In_format_1_a_32nds_price_still_reads_the_field_first_and_the_column_when_the_field_is_empty()
    {
        var field = Apply(PriceOfColumnProfile(1), ("Ref", "T1"), ("Qty", "100-00"), ("Px", "99-01"));
        Assert.Equal(100m, field.Values["Price"].Number);

        var column = Apply(PriceOfColumnProfile(1), ("Ref", "T1"), ("Qty", null), ("Px", "99-01"));
        Assert.Equal(99.03125m, column.Values["Price"].Number);
    }

    [Fact]
    public void A_32nds_price_read_from_a_field_that_only_a_rule_writes_is_read_from_that_field()
    {
        var json = Profile(
            2,
            QuantityColumns,
            [KeyField, "{ \"name\": \"Raw\", \"type\": \"Text\", \"role\": \"Identity\" }", Field("Price", "Decimal", "Economic", 5)],
            SideText([KeyRule, Call("text.copy", "\"from\": \"Qty\", \"to\": \"Raw\"")], [Call("price.from32nds", "\"from\": \"Raw\", \"to\": \"Price\"")], [], []));

        var row = Apply(json, ("Ref", "T1"), ("Qty", "99-01"));
        Assert.Empty(row.Diagnostics);
        Assert.Equal(99.03125m, row.Values["Price"].Number);

        var blank = Apply(json, ("Ref", "T1"), ("Qty", null));
        Assert.True(blank.Values["Price"].IsNull);
        Assert.Empty(blank.Diagnostics);
    }

    // The reviewer's own pair of files: 33.333 against 33.33, with the other field agreeing. Through decimal.scale (factor 1)
    // and through quantity.absolute the entry was Exact, because the 33.333 was rounded to 33.33 before the comparison.
    private static IReconciliationResult Whole(int version, string rule, string left, string right) =>
        Reconciler.Run(
            Compile(QuantityProfile(version, rule, 2, diff: "\"Quantity\": { }")),
            Table("left", left),
            Table("right", right),
            ReferenceDataSet.Empty);

    private static RecordSource Table(string name, string quantity) =>
        RecordSources.FromObjects(name, [new[] { name[..1] + "1", "T1", quantity }], new SourceMap<string[]>().Text("Id", row => row[0]).Text("Ref", row => row[1]).Text("Qty", row => row[2]));

    [Theory]
    [InlineData("decimal.parse")]
    [InlineData("decimal.scale")]
    [InlineData("quantity.absolute")]
    public void The_pair_33_333_against_33_33_is_quarantined_in_format_2_and_not_exact(string rule)
    {
        var result = Whole(2, rule, "33.333", "33.33");

        Assert.Equal(Alignment.RightOnly, Assert.Single(result.Entries).Alignment);
        Assert.Equal(1, result.Summary.Quarantined);
        var left = Assert.Single(result.Rows, row => row.Row.RowKey == "l1");
        Assert.Equal(Disposition.Quarantined, left.Disposition);
        Assert.Equal("DecimalBeyondScale", Assert.Single(left.Diagnostics).Code);
    }

    [Theory]
    [InlineData("decimal.parse")]
    [InlineData("decimal.scale")]
    [InlineData("quantity.absolute")]
    public void The_pair_33_330_against_33_33_is_exact_in_format_2(string rule)
    {
        var entry = Assert.Single(Whole(2, rule, "33.330", "33.33").Entries);

        Assert.Equal((Alignment.Matched, FieldOutcome.Exact), (entry.Alignment, entry.Outcome));
    }

    [Theory]
    [InlineData("decimal.parse")]
    [InlineData("decimal.scale")]
    [InlineData("quantity.absolute")]
    public void The_pair_33_333_against_33_33_is_exact_in_format_1_as_it_always_was(string rule)
    {
        var result = Whole(1, rule, "33.333", "33.33");

        var entry = Assert.Single(result.Entries);
        Assert.Equal((Alignment.Matched, FieldOutcome.Exact), (entry.Alignment, entry.Outcome));
        Assert.Equal(0, result.Summary.Quarantined);
    }

    // The derivation rules round by definition, and the plan says so: what they write is derived, not read from the source.
    [Fact]
    public void The_plan_says_which_rules_read_a_number_from_the_source_and_which_round_a_derived_one()
    {
        var side = SideText(
            [KeyRule, Symbol("Kind", "AssetClass"), Symbol("Code", "Side")],
            [
                Number("Qty", "Quantity"),
                Call("price.from32nds", "\"from\": \"Px\", \"to\": \"Price\""),
                Number("Accrued", "Accrued"),
                Number("Net", "NetCash"),
                Call("decimal.scale", "\"from\": \"Fee\", \"to\": \"Fees\", \"factor\": \"1\""),
            ],
            [
                Call("quantity.absolute", "\"from\": \"Qty\", \"to\": \"Absolute\""),
                Call("price.dirtyToClean", "\"to\": \"Price\""),
                Call("fees.inferFromNet", "\"to\": \"Derived\""),
            ],
            []);
        string[] fields = [.. Issue73ReadContractTests.TradeFields, Field("Absolute", "Decimal", "Economic", 0), Field("Derived", "Decimal", "Economic", 2)];

        var plan = Compile(Profile(2, Issue73ReadContractTests.TradeColumns, fields, side)).Plan;

        Assert.Equal(NumberOrigin.Derived, plan.Left.Rules.Single(rule => rule.RuleId is "price.dirtyToClean").WritesNumber);
        Assert.Equal(NumberOrigin.Derived, plan.Left.Rules.Single(rule => rule.RuleId is "fees.inferFromNet").WritesNumber);
        Assert.All(plan.Left.Rules.Where(rule => rule.RuleId is "decimal.parse" or "decimal.scale" or "quantity.absolute" or "price.from32nds"), rule =>
            Assert.Equal(NumberOrigin.Source, rule.WritesNumber));
    }
}
