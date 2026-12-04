using RecDiffy.Results;
using static RecDiffy.Tests.Issue73ReadContractTests;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// Issue 73, the declared type of what a rule or an attribution reads. In a profile of format version 2 an attribution explains a
// difference in a Decimal field from Decimal terms, and a field a rule or an attribution reads as text by a fixed name is not a
// Decimal or a Date field, whose text keeps its scale or its format. Each is refused at compile. A cell that is not a Decimal reads
// as the number 0, so without the refusal a pro rata explanation of a Symbol, a Date or a Text field reads 0 x quantity / quantity
// = 0 and accepts any difference. These are the cases PR6a to PR6h of the third review. Format version 1 compiles the same text and
// gives the result it always gave. Every profile declares a culture.
public class Issue73AttributionTypeTests
{
    private const string Attributed = "AttributedOnNonDecimalField";

    private const string TermCode = "AttributionTermNotDecimal";

    private const string TextCode = "TextArgumentOnTypedField";

    private static readonly string[] Columns = ["Id", "Ref", "Qty", "Amt", "Dt"];

    private const string Beside = "\"Quantity\": { \"tolerance\": { \"absolute\": 5 } }, \"Amount\": { \"attributed\": \"trading.proRataToQuantity\" }";

    private const string Inside = "\"Quantity\": { \"tolerance\": { \"absolute\": 5 } }, \"Amount\": { \"tolerance\": { \"attributed\": \"trading.proRataToQuantity\" } }";

    private const string DateRule = "{ \"rule\": \"date.parse\", \"from\": \"Dt\", \"to\": \"Amount\", \"formats\": [ \"yyyy-MM-dd\" ] }";

    private static readonly string SymbolWriter = Symbol("Amt", "Amount");

    private static readonly string TextWriter = "{ \"rule\": \"text.copy\", \"from\": \"Amt\", \"to\": \"Amount\" }";

    private static readonly string IdentifierWriter = "{ \"rule\": \"identifier.map\", \"from\": \"Amt\", \"to\": \"Amount\", \"scheme\": \"X\" }";

    private static string AmountProfile(int version, string type, string[] identify, string[] parse, string diff, int? scale = null) =>
        Profile(
            version,
            Columns,
            [KeyField, Field("Quantity", "Decimal", "Economic", 0), Field("Amount", type, "Economic", scale)],
            SideText([KeyRule, .. identify], [Number("Qty", "Quantity"), .. parse], [], []),
            diff);

    private static string SymbolAmount(int version, string diff) => AmountProfile(version, "Symbol", [SymbolWriter], [], diff);

    private static string Row(string id, string qty, string amount) => $"{id},T1,{qty},{amount},2025-01-02";

    private static IReconciliationResult Run(string profile, string left, string right) =>
        SemanticsGroupAHarness.Run(profile, "Id,Ref,Qty,Amt,Dt\n" + left, "Id,Ref,Qty,Amt,Dt\n" + right);

    private static string[] Whole(IReconciliationResult result) => [.. result.Entries.Select(entry => entry.Alignment + "/" + entry.Outcome)];

    private static ProfileError[] Errors(string json, string code) => [.. SemanticsGroupCHarness.Refusal(json).Where(error => error.Code == code)];

    // PR6a and PR6e. A Symbol or a Text field that names the pro rata explanation beside it is refused. The field is compared once, so once.
    [Theory]
    [InlineData("Symbol")]
    [InlineData("Text")]
    [InlineData("Identifier")]
    public void An_attribution_beside_a_field_that_is_not_a_decimal_is_refused(string type)
    {
        var json = type switch
        {
            "Symbol" => SymbolAmount(2, Beside),
            "Text" => AmountProfile(2, "Text", [TextWriter], [], Beside),
            _ => AmountProfile(2, "Identifier", [IdentifierWriter], [], Beside),
        };

        var error = Assert.Single(Errors(json, Attributed));

        Assert.Contains("'Amount'", error.Message, StringComparison.Ordinal);
        Assert.Contains(type, error.Message, StringComparison.Ordinal);
        Assert.Contains("trading.proRataToQuantity", error.Message, StringComparison.Ordinal);
    }

    // PR6d. A Date field.
    [Fact]
    public void An_attribution_beside_a_date_field_is_refused()
    {
        var error = Assert.Single(Errors(AmountProfile(2, "Date", [], [DateRule], Beside), Attributed));

        Assert.Contains("Date", error.Message, StringComparison.Ordinal);
    }

    // PR6c. The attribution inside the tolerance was refused already, in both formats.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void An_attribution_inside_the_tolerance_of_a_field_that_is_not_a_decimal_is_still_refused(int version)
    {
        var errors = SemanticsGroupCHarness.Refusal(SymbolAmount(version, Inside));

        Assert.Contains(errors, error => error.Code == "ToleranceMismatch");
    }

    // PR6b and PR6g. Format version 1 compiles it and gives the result it always gave.
    [Fact]
    public void Format_version_1_still_compiles_an_attribution_beside_a_symbol_field_and_gives_the_base_result()
    {
        var profile = SymbolAmount(1, Beside);

        var different = Run(profile, Row("L1", "100", "A"), Row("R1", "102", "B"));
        var same = Run(profile, Row("L1", "100", "A"), Row("R1", "100", "B"));

        Assert.Equal(FieldOutcome.WithinTolerance, OutcomeOf(different, "Amount"));
        Assert.Equal(["Matched/Exact"], Whole(same), StringComparer.Ordinal);
    }

    // PR6h. The control without the attribution: the symbols differ, and that is a break.
    [Fact]
    public void A_symbol_field_with_no_attribution_breaks_when_the_symbols_differ()
    {
        var profile = SymbolAmount(2, "\"Quantity\": { \"tolerance\": { \"absolute\": 5 } }");

        var result = Run(profile, Row("L1", "100", "A"), Row("R1", "100", "B"));

        Assert.Equal(FieldOutcome.Break, OutcomeOf(result, "Amount"));
    }

    // A Decimal field still compiles with the attribution beside it, and the explanation is the one it always was: amounts of 1000 and
    // 1020 on quantities of 100 and 102 are the same price.
    [Fact]
    public void An_attribution_beside_a_decimal_field_compiles_and_explains_a_difference_that_follows_the_quantity()
    {
        var profile = AmountProfile(2, "Decimal", [], [Number("Amt", "Amount")], Beside, 2);

        var result = Run(profile, Row("L1", "100", "1000.00"), Row("R1", "102", "1020.00"));

        Assert.Equal(FieldOutcome.WithinTolerance, OutcomeOf(result, "Amount"));
    }

    [Fact]
    public void An_attribution_beside_a_decimal_field_does_not_explain_a_difference_that_does_not_follow_the_quantity()
    {
        var profile = AmountProfile(2, "Decimal", [], [Number("Amt", "Amount")], Beside, 2);

        var result = Run(profile, Row("L1", "100", "1000.00"), Row("R1", "102", "1500.00"));

        Assert.Equal(FieldOutcome.Break, OutcomeOf(result, "Amount"));
    }

    private static readonly string[] TradeColumns = ["Id", "Ref", "Side", "Kind", "Qty", "Px", "Accrued", "Fee", "Net"];

    private const string NetCash = "\"NetCash\": { \"tolerance\": { \"attributed\": \"trading.netCash\" } }";

    private static string[] TradeFieldsWith(string field, string type, string role) =>
        [.. TradeFields.Select(declared => declared.Contains($"\"name\": \"{field}\"", StringComparison.Ordinal)
            ? "{ \"name\": \"" + field + "\", \"type\": \"" + type + "\", \"role\": \"" + role + "\"" + (type is "Decimal" ? ", \"scale\": 2" : "") + " }"
            : declared)];

    private static string WriterOf(string column, string field, string type) =>
        type switch
        {
            "Symbol" => Symbol(column, field),
            "Text" => "{ \"rule\": \"text.copy\", \"from\": \"" + column + "\", \"to\": \"" + field + "\" }",
            "Identifier" => "{ \"rule\": \"identifier.map\", \"from\": \"" + column + "\", \"to\": \"" + field + "\", \"scheme\": \"X\" }",
            "Date" => "{ \"rule\": \"date.parse\", \"from\": \"" + column + "\", \"to\": \"" + field + "\", \"formats\": [ \"yyyy-MM-dd\" ] }",
            _ => Number(column, field),
        };

    private static readonly (string Column, string Field)[] Writers = [("Side", "Side"), ("Kind", "AssetClass"), ("Qty", "Quantity"), ("Px", "Price"), ("Accrued", "Accrued"), ("Fee", "Fees"), ("Net", "NetCash")];

    private static readonly string[] Texts = ["Side", "AssetClass"];

    // Every field is written by the rule of its own type, except the one declared with another type, which is written by the rule of that type.
    private static string[] TradeRules(string field, string type) =>
        [KeyRule, .. Writers.Select(writer => writer.Field == field ? WriterOf(writer.Column, writer.Field, type) : Texts.Contains(writer.Field, StringComparer.Ordinal) ? Symbol(writer.Column, writer.Field) : Number(writer.Column, writer.Field))];

    private static string Placed(string[] rules, string[] derive) =>
        SideText(
            [.. rules.Where(rule => rule.Contains("symbol.map", StringComparison.Ordinal) || rule.Contains("text.copy", StringComparison.Ordinal) || rule.Contains("identifier.map", StringComparison.Ordinal))],
            [.. rules.Where(rule => rule.Contains("decimal.parse", StringComparison.Ordinal) || rule.Contains("date.parse", StringComparison.Ordinal))],
            derive,
            []);

    private static string TradeWith(int version, string field, string type) =>
        Profile(version, TradeColumns, TradeFieldsWith(field, type, "Economic"), Placed(TradeRules(field, type), []), NetCash);

    // The terms of the net cash explanation are numbers. A term that is declared as anything else would read as 0.
    [Theory]
    [InlineData("Quantity", "Symbol")]
    [InlineData("Price", "Symbol")]
    [InlineData("Accrued", "Symbol")]
    [InlineData("Fees", "Symbol")]
    [InlineData("Quantity", "Text")]
    [InlineData("Price", "Text")]
    [InlineData("Accrued", "Text")]
    [InlineData("Fees", "Text")]
    [InlineData("Quantity", "Date")]
    [InlineData("Price", "Date")]
    [InlineData("Accrued", "Date")]
    [InlineData("Fees", "Date")]
    [InlineData("Quantity", "Identifier")]
    [InlineData("Price", "Identifier")]
    [InlineData("Accrued", "Identifier")]
    [InlineData("Fees", "Identifier")]
    public void An_attribution_whose_term_is_not_a_decimal_field_is_refused(string term, string type)
    {
        var error = Assert.Single(Errors(TradeWith(2, term, type), TermCode));

        Assert.Contains("trading.netCash", error.Message, StringComparison.Ordinal);
        Assert.Contains("'" + term + "'", error.Message, StringComparison.Ordinal);
        Assert.Contains(type, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_pro_rata_term_is_the_quantity_and_a_quantity_that_is_not_a_decimal_is_refused()
    {
        string[] fields = [KeyField, Field("Quantity", "Symbol", "Economic"), Field("Amount", "Decimal", "Economic", 2)];
        var side = SideText([KeyRule, Symbol("Qty", "Quantity")], [Number("Amt", "Amount")], [], []);

        var json = Profile(2, Columns, fields, side, "\"Amount\": { \"attributed\": \"trading.proRataToQuantity\" }");

        var error = Assert.Single(Errors(json, TermCode));
        Assert.Contains("'Quantity'", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Quantity")]
    [InlineData("Fees")]
    public void Format_version_1_compiles_an_attribution_whose_term_is_not_a_decimal_field(string term)
    {
        var compiled = Compile(TradeWith(1, term, "Symbol"));

        Assert.Equal(1, compiled.FormatVersion);
    }

    [Fact]
    public void A_net_cash_profile_whose_terms_are_all_decimal_compiles_in_format_version_2()
    {
        var compiled = Compile(Profile(2, TradeColumns, TradeFields, TradeSide, NetCash));

        Assert.Equal(2, compiled.FormatVersion);
    }

    // The selectors of the net cash explanation are read by their text. A Decimal or a Date field would read as 1 or as 1.00.
    [Theory]
    [InlineData("AssetClass", "Decimal")]
    [InlineData("AssetClass", "Date")]
    [InlineData("Side", "Decimal")]
    [InlineData("Side", "Date")]
    public void An_attribution_whose_selector_is_a_decimal_or_a_date_field_is_refused(string selector, string type)
    {
        var error = Assert.Single(Errors(TradeWith(2, selector, type), TextCode));

        Assert.Contains("trading.netCash", error.Message, StringComparison.Ordinal);
        Assert.Contains("'" + selector + "'", error.Message, StringComparison.Ordinal);
        Assert.Contains(type, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("AssetClass", "Decimal")]
    [InlineData("Side", "Date")]
    public void Format_version_1_compiles_an_attribution_whose_selector_is_a_decimal_or_a_date_field(string selector, string type)
    {
        var compiled = Compile(TradeWith(1, selector, type));

        Assert.Equal(1, compiled.FormatVersion);
    }

    // fees.inferFromNet reads Side and AssetClass by the text they hold, whatever its arguments say.
    private static string Infer(int version, string field, string type) =>
        Profile(version, TradeColumns, TradeFieldsWith(field, type, "Identity"), Placed([.. TradeRules(field, type).Where(rule => rule.Contains("\"to\": \"Fees\"", StringComparison.Ordinal) is false)], ["{ \"rule\": \"fees.inferFromNet\", \"to\": \"Fees\" }"]), "");

    [Theory]
    [InlineData("Side", "Decimal")]
    [InlineData("Side", "Date")]
    [InlineData("AssetClass", "Decimal")]
    [InlineData("AssetClass", "Date")]
    public void A_rule_that_reads_a_field_by_its_fixed_name_as_text_is_refused_when_the_field_is_a_decimal_or_a_date(string field, string type)
    {
        var errors = Errors(Infer(2, field, type), TextCode);

        Assert.Equal(2, errors.Length);
        Assert.All(errors, error =>
        {
            Assert.Contains("fees.inferFromNet", error.Message, StringComparison.Ordinal);
            Assert.Contains("'" + field + "'", error.Message, StringComparison.Ordinal);
            Assert.Contains(type, error.Message, StringComparison.Ordinal);
        });
    }

    [Theory]
    [InlineData("Side", "Decimal")]
    [InlineData("AssetClass", "Date")]
    public void Format_version_1_compiles_a_rule_that_reads_a_field_by_its_fixed_name_as_text_from_a_decimal_or_a_date(string field, string type)
    {
        var compiled = Compile(Infer(1, field, type));

        Assert.Equal(1, compiled.FormatVersion);
    }

    [Fact]
    public void A_rule_that_reads_a_field_by_its_fixed_name_as_text_from_a_symbol_field_compiles()
    {
        var compiled = Compile(Infer(2, "Side", "Symbol"));

        Assert.Equal(2, compiled.FormatVersion);
    }
}
