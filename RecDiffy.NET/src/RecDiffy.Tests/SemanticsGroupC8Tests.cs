using static RecDiffy.Tests.SemanticsGroupAHarness;
using static RecDiffy.Tests.SemanticsGroupCHarness;

namespace RecDiffy.Tests;

// Group C8: a profile of format version 2 is refused when its rules cannot be told to write what the profile says.
// Enforced: (a) a compared field that nothing fills on a side, (b) a rule that says it does not rewrite its input and
// writes the field it reads, and (c) two writers of one field whose conditions are not provably exclusive, checked
// across every pair of writers and not only a writer and the one before it.
// Not enforced: (d) a writer that can only write nothing. Deciding it needs each rule to state when its output is empty.
public class SemanticsGroupC8Tests
{
    private static readonly string[] TradeFields =
    [
        KeyField,
        Field("Side", "Symbol", "Identity"),
        Field("AssetClass", "Symbol", "Identity"),
        Field("Quantity", "Decimal", "Identity", 0),
        Field("Price", "Decimal", "Identity", 2),
        Field("Accrued", "Decimal", "Identity", 2),
        Field("NetCash", "Decimal", "Economic", 2),
    ];

    private static readonly string[] TradeIdentify = [KeyRule, Symbol("Side", "Side"), Symbol("Kind", "AssetClass")];

    private static readonly string[] TradeParse = [Number("Qty", "Quantity"), Number("Px", "Price"), Number("Accrued", "Accrued"), Number("Net", "NetCash")];

    private static readonly string[] TradeColumns = ["Id", "Ref", "Side", "Kind", "Qty", "Px", "Accrued", "Net"];

    private const string TradeTable = "Id,Ref,Side,Kind,Qty,Px,Accrued,Net";

    private static string F3(int version, string rule = "{ \"rule\": \"fees.inferFromNet\", \"to\": \"NetCash\" }", string[]? extraFields = null) =>
        Build(
            version,
            fields: string.Join(", ", [.. TradeFields, .. extraFields ?? []]),
            identify: TradeIdentify,
            parse: TradeParse,
            derive: [rule],
            columns: [.. TradeColumns, "Persp"]);

    // ---- (a) a compared field nothing fills ---------------------------------------------------------------------

    private static string A1(int version, string diffFields = "") =>
        Build(
            version,
            fields: string.Join(", ", KeyField, Field("Notional", "Decimal", "Economic", 2)),
            parse: [],
            columns: ["Id", "Ref", "Notional"],
            diffFields: diffFields);

    [Fact]
    public void A1_a_compared_field_that_no_rule_fills_is_refused_in_version_two()
    {
        var error = Only(A1(2));

        Assert.Equal("FieldNotProduced", error.Code);
        Assert.Equal("Path 'all' compares 'Notional', which a side does not write.", error.Message);
    }

    [Fact]
    public void A1_in_version_one_the_same_profile_compiles_and_reports_the_two_blanks_as_exact()
    {
        var result = Run(A1(1), "Id,Ref,Notional\nL1,T1,100.00", "Id,Ref,Notional\nR1,T1,250.00");

        Assert.Equal(Results.FieldOutcome.Exact, result.Entries.Single().Outcome);
    }

    [Fact]
    public void A_compared_field_that_is_listed_in_diff_fields_is_reported_once()
    {
        var errors = Refusal(A1(2, "\"Notional\": { }"));

        Assert.Single(errors);
    }

    [Fact]
    public void A_field_written_by_one_side_only_is_refused_in_version_two()
    {
        var text = Build(2, fields: string.Join(", ", KeyField, Field("Amount", "Decimal", "Economic", 2)))
            .Replace("\"right\": { \"identify\": [ " + KeyRule + " ], \"parse\": [ " + Number("Amt", "Amount") + " ]", "\"right\": { \"identify\": [ " + KeyRule + " ], \"parse\": [ ]", StringComparison.Ordinal);

        Assert.Equal("Path 'all' compares 'Amount', which a side does not write.", Only(text).Message);
    }

    // ---- (b) a rule that writes over its own input --------------------------------------------------------------

    [Fact]
    public void F3_a_derived_value_written_over_its_own_input_is_refused_in_version_two_on_each_side()
    {
        var errors = Refusal(F3(2));

        Assert.Equal(["WritesOwnInput", "WritesOwnInput"], errors.Select(error => error.Code), StringComparer.Ordinal);
        Assert.Equal(
            "normalization.left.derive[0]: fees.inferFromNet reads 'NetCash' and writes it, and it does not rewrite its own input, so what it writes replaces what it read. Write the result to a different field.",
            errors[0].Message);
        Assert.StartsWith("normalization.right.derive[0]:", errors[1].Message, StringComparison.Ordinal);
    }

    [Fact]
    public void F3_in_version_one_the_same_profile_compiles_and_reports_an_unexplained_net_cash_as_exact()
    {
        var result = Run(
            F3(1),
            TradeTable + "\nL1,T1,BUY,Swap,10,1.00,0,100.00",
            TradeTable + "\nR1,T1,BUY,Swap,10,1.00,0,999999.00");

        Assert.Equal(Results.FieldOutcome.Exact, result.Entries.Single().Outcome);
    }

    [Fact]
    public void A_rule_that_writes_another_field_from_what_it_reads_is_accepted_in_version_two()
    {
        var text = F3(2, "{ \"rule\": \"fees.inferFromNet\", \"to\": \"Fees\" }", [Field("Fees", "Decimal", "Economic", 2)]);

        Assert.Equal(2, Compile(text).FormatVersion);
    }

    [Fact]
    public void A_rule_that_declares_it_rewrites_its_input_is_accepted_in_version_two()
    {
        var text = F3(2, "{ \"rule\": \"cash.toPerspective\", \"to\": \"NetCash\", \"perspective\": \"Persp\", \"invertWhen\": \"DEALER\" }");

        Assert.Equal(2, Compile(text).FormatVersion);
    }

    [Fact]
    public void A_rule_that_declares_nothing_is_not_checked_for_its_own_input()
    {
        var registry = RuleRegistry.CreateCore().Register("custom.touch", Rules.RulePhase.Derive, ["to"], (call, _, _) => new Touch(call.Strings["to"]));
        var text = Build(2, derive: ["{ \"rule\": \"custom.touch\", \"to\": \"Amount\" }"]);

        Assert.Equal(2, Reconciler.Compile(ProfileDocument.Parse(text), registry).FormatVersion);
    }

    // ---- (c) writers whose conditions can overlap ----------------------------------------------------------------

    private static string Writer(string column, string when) =>
        "{ \"rule\": \"decimal.parse\", \"from\": \"" + column + "\", \"to\": \"Amount\", \"when\": { \"field\": \"K\", \"equals\": \"" + when + "\" } }";

    private static string F4(int version, params string[] writers) =>
        Build(
            version,
            fields: string.Join(", ", KeyField, Field("K", "Symbol", "Identity"), Field("Amount", "Decimal", "Economic", 2)),
            identify: [KeyRule, Symbol("K", "K")],
            parse: writers,
            columns: ["Id", "Ref", "K", "A", "B", "Empty"]);

    [Fact]
    public void F4_a_third_writer_that_overlaps_the_first_is_refused_in_version_two()
    {
        var errors = Refusal(F4(2, Writer("A", "1"), Writer("B", "2"), Writer("Empty", "1")));
        var error = errors[0];

        Assert.StartsWith("right field", errors[1].Message, StringComparison.Ordinal);

        Assert.Equal("AmbiguousWrite", error.Code);
        Assert.Equal(
            "left field 'Amount' is written by 'decimal.parse' (normalization.left.parse[0]) and 'decimal.parse' (normalization.left.parse[2]), and nothing proves their conditions never both hold. Give them when clauses on one field that exclude each other.",
            error.Message);
    }

    [Fact]
    public void F4_in_version_one_the_same_profile_compiles_and_a_blank_overwrites_the_value()
    {
        var result = Run(
            F4(1, Writer("A", "1"), Writer("B", "2"), Writer("Empty", "1")),
            "Id,Ref,K,A,B,Empty\nL1,T1,1,5.00,6.00,",
            "Id,Ref,K,A,B,Empty\nR1,T1,1,500.00,6.00,");

        Assert.Equal(Results.FieldOutcome.Exact, result.Entries.Single().Outcome);
    }

    [Fact]
    public void Three_writers_with_pairwise_different_values_of_one_field_are_accepted()
    {
        Assert.Equal(2, Compile(F4(2, Writer("A", "1"), Writer("B", "2"), Writer("Empty", "3"))).FormatVersion);
    }

    [Fact]
    public void Two_adjacent_writers_with_the_same_condition_are_refused_in_both_versions()
    {
        foreach (var version in new[] { 1, 2 })
            Assert.Contains(Refusal(F4(version, Writer("A", "1"), Writer("B", "1"))), error => error.Code == "AmbiguousWrite");
    }

    [Fact]
    public void A_writer_with_no_condition_after_a_conditional_one_is_refused_in_both_versions()
    {
        const string Always = "{ \"rule\": \"decimal.parse\", \"from\": \"B\", \"to\": \"Amount\" }";

        foreach (var version in new[] { 1, 2 })
            Assert.Contains(Refusal(F4(version, Writer("A", "1"), Always)), error => error.Code == "AmbiguousWrite");
    }

    [Fact]
    public void Exclusive_values_do_not_count_when_a_rule_between_the_writers_can_change_the_field()
    {
        string Text(int version) => Build(
            version,
            fields: string.Join(", ", KeyField, "{ \"name\": \"K\", \"type\": \"Decimal\", \"role\": \"Identity\", \"scale\": 0 }", Field("Amount", "Decimal", "Economic", 2)),
            parse: [Writer("A", "1"), Number("Other", "K"), Writer("B", "2"), Writer("C", "3")],
            columns: ["Id", "Ref", "K", "A", "B", "C", "Other"]);

        var error = Refusal(Text(2))[0];

        Assert.Equal("AmbiguousWrite", error.Code);
        Assert.Contains("(normalization.left.parse[0]) and 'decimal.parse' (normalization.left.parse[3])", error.Message, StringComparison.Ordinal);
        Assert.Equal(1, Compile(Text(1)).FormatVersion);
    }

    [Fact]
    public void A_writer_that_rewrites_the_field_it_reads_does_not_overlap_the_writers_before_it()
    {
        var text = F3(2, "{ \"rule\": \"cash.toPerspective\", \"to\": \"NetCash\", \"perspective\": \"Persp\", \"invertWhen\": \"DEALER\" }");

        Assert.Equal(2, Compile(text).FormatVersion);
    }

    private sealed class Touch(string to) : Rules.INormalizationRule
    {
        public string RuleId => "custom.touch";

        public Rules.RulePhase Phase => Rules.RulePhase.Derive;

        public IReadOnlyList<FieldId> Reads => [new FieldId(to)];

        public IReadOnlyList<FieldId> Writes => [new FieldId(to)];

        public void Apply(ref Rules.RowContext row) => row = row with { };
    }
}
