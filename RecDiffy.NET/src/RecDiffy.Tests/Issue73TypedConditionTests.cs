using RecDiffy.Results;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// Issue 73, typed conditions. In a profile of format version 2 a condition on a field compares the field's typed value, and the
// author says which comparison they mean by how they write the operand: 100 is a number, "100" is text. A field that holds nothing
// is unknown, and no source column of the same name stands in for it. These tests run whole reconciliations. Every profile
// declares a culture, and every table is the text of a file.
public class Issue73TypedConditionTests
{
    internal static readonly string[] Columns = ["Id", "Ref", "Qty", "Amt", "Kind", "Desk", "AssetClass", "TradeDate"];

    private const string Header = "Id,Ref,Qty,Amt,Kind,Desk,AssetClass,TradeDate";

    internal static readonly string[] Fields =
    [
        KeyField,
        Field("Quantity", "Decimal", "Economic", 2),
        Field("Amount", "Decimal", "Economic", 2),
        "{ \"name\": \"AssetClass\", \"type\": \"Symbol\", \"role\": \"Identity\" }",
        Field("TradeDate", "Date", "Economic"),
    ];

    private static string Row(string id, string quantity, string amount, string kind = "Bond", string desk = "A", string assetClass = "Bond", string date = "2026-01-05") =>
        $"{id},T1,{quantity},{amount},{kind},{desk},{assetClass},{date}";

    private static string Table(string row) => Header + "\n" + row;

    // AssetClass is written from Kind, and only for Desk A. The same name is also a source column.
    internal static string TradeSide(bool classOnlyForDeskA = false) => Issue73ReadContractTests.SideText(
        [KeyRule, classOnlyForDeskA
            ? Issue73ReadContractTests.Call("symbol.map", "\"from\": \"Kind\", \"to\": \"AssetClass\"", Issue73ReadContractTests.Equal("Desk", "A"))
            : Symbol("Kind", "AssetClass")],
        [Number("Qty", "Quantity"), Number("Amt", "Amount"), Issue73ReadContractTests.Call("date.parse", "\"from\": \"TradeDate\", \"to\": \"TradeDate\", \"formats\": [ \"yyyy-MM-dd\" ]")],
        [],
        []);

    internal static string Applicable(string clause) => "\"Amount\": { \"applicableWhen\": " + clause + " }";

    internal static string Profile(string clause, bool classOnlyForDeskA = false) =>
        Issue73ReadContractTests.Profile(2, Columns, Fields, TradeSide(classOnlyForDeskA), Applicable(clause));

    internal static string When(string field, string operand) => "{ \"field\": \"" + field + "\", " + operand + " }";

    private static ResultEntry Single(string profile, string left, string right) =>
        Assert.Single(Run(profile, Table(left), Table(right)).Entries);

    // Amounts 10.00 against 99.00 are a break whenever Amount is compared. Quantity agrees as a number.
    private static (string Left, string Right) Amounts(string leftQuantity, string rightQuantity) =>
        (Row("L1", leftQuantity, "10.00"), Row("R1", rightQuantity, "99.00"));

    public static TheoryData<string, string> Spellings => new()
    {
        { "100", "100" },
        { "100", "100.0" },
        { "100", "100.00" },
        { "100.0", "100" },
        { "100.0", "100.0" },
        { "100.0", "100.00" },
        { "100.00", "100" },
        { "100.00", "100.0" },
        { "100.00", "100.00" },
    };

    [Theory]
    [MemberData(nameof(Spellings))]
    public void An_unquoted_operand_is_a_number_whatever_spelling_each_file_uses(string leftQuantity, string rightQuantity)
    {
        var (left, right) = Amounts(leftQuantity, rightQuantity);

        var entry = Single(Profile(When("Quantity", "\"equals\": 100")), left, right);

        Assert.Equal(FieldOutcome.Break, entry.Outcome);
        Assert.Equal(FieldOutcome.Break, Assert.Single(entry.Diffs).Outcome);
        Assert.Equal("Amount", Assert.Single(entry.Diffs).Field.Name);
    }

    [Fact]
    public void An_operand_written_with_decimals_is_the_same_number_as_one_written_without()
    {
        var (left, right) = Amounts("100", "100");

        var entry = Single(Profile(When("Quantity", "\"equals\": 100.00")), left, right);

        Assert.Equal(FieldOutcome.Break, entry.Outcome);
    }

    [Fact]
    public void A_number_that_the_field_does_not_hold_skips_the_field_and_the_entry_is_exact()
    {
        var (left, right) = Amounts("101", "101.00");

        var entry = Single(Profile(When("Quantity", "\"equals\": 100")), left, right);

        Assert.Equal(FieldOutcome.Exact, entry.Outcome);
        Assert.Empty(entry.Diffs);
    }

    [Theory]
    [InlineData("0", "0")]
    [InlineData("0.00", "0")]
    [InlineData("0.00", "0.0")]
    public void Not_equals_a_number_is_false_for_every_spelling_of_that_number(string leftQuantity, string rightQuantity)
    {
        var (left, right) = Amounts(leftQuantity, rightQuantity);

        var entry = Single(Profile(When("Quantity", "\"notEquals\": 0")), left, right);

        Assert.Equal(FieldOutcome.Exact, entry.Outcome);
        Assert.Empty(entry.Diffs);
    }

    [Fact]
    public void Not_equals_a_number_is_true_for_another_number()
    {
        var (left, right) = Amounts("5.00", "5");

        var entry = Single(Profile(When("Quantity", "\"notEquals\": 0")), left, right);

        Assert.Equal(FieldOutcome.Break, entry.Outcome);
    }

    [Theory]
    [InlineData("100", true)]
    [InlineData("200.50", true)]
    [InlineData("200.5", true)]
    [InlineData("300", false)]
    public void An_in_list_of_numbers_holds_for_each_of_its_numbers_in_any_spelling(string quantity, bool compared)
    {
        var (left, right) = Amounts(quantity, quantity);

        var entry = Single(Profile(When("Quantity", "\"in\": [ 100.0, 200.50 ]")), left, right);

        Assert.Equal(compared ? FieldOutcome.Break : FieldOutcome.Exact, entry.Outcome);
    }

    [Fact]
    public void An_in_list_may_mix_a_number_and_the_empty_text()
    {
        var (left, right) = Amounts("100", "100.00");

        var entry = Single(Profile(When("Quantity", "\"in\": [ \"\", 100 ]")), left, right);

        Assert.Equal(FieldOutcome.Break, entry.Outcome);
    }

    [Fact]
    public void A_date_field_is_compared_as_a_date_with_an_iso_operand()
    {
        var (left, right) = Amounts("1", "1");

        Assert.Equal(FieldOutcome.Break, Single(Profile(When("TradeDate", "\"equals\": \"2026-01-05\"")), left, right).Outcome);
        Assert.Equal(FieldOutcome.Exact, Single(Profile(When("TradeDate", "\"equals\": \"2026-01-06\"")), left, right).Outcome);
        Assert.Equal(FieldOutcome.Exact, Single(Profile(When("TradeDate", "\"notEquals\": \"2026-01-05\"")), left, right).Outcome);
    }

    [Fact]
    public void A_text_field_still_compares_exact_text_so_bond_is_not_Bond()
    {
        var upper = Amounts("1", "1");
        var lower = (Left: Row("L1", "1", "10.00", kind: "bond", assetClass: "bond"), Right: Row("R1", "1", "99.00", kind: "bond", assetClass: "bond"));
        var profile = Profile(When("AssetClass", "\"equals\": \"Bond\""));

        Assert.Equal(FieldOutcome.Break, Single(profile, upper.Left, upper.Right).Outcome);
        Assert.Equal(FieldOutcome.Exact, Single(profile, lower.Left, lower.Right).Outcome);
    }

    [Fact]
    public void A_source_column_compares_its_trimmed_text()
    {
        var spaced = (Left: Row("L1", "1", "10.00", desk: " HOUSE "), Right: Row("R1", "1", "99.00", desk: "HOUSE"));
        var other = (Left: Row("L1", "1", "10.00", desk: "FLOOR"), Right: Row("R1", "1", "99.00", desk: "FLOOR"));
        var profile = Profile(When("Desk", "\"equals\": \"HOUSE\""));

        Assert.Equal(FieldOutcome.Break, Single(profile, spaced.Left, spaced.Right).Outcome);
        Assert.Equal(FieldOutcome.Exact, Single(profile, other.Left, other.Right).Outcome);
    }

    [Fact]
    public void A_field_left_empty_by_its_writers_own_condition_is_unknown_even_when_a_column_of_the_same_name_holds_text()
    {
        var clause = When("AssetClass", "\"equals\": \"Bond\"");
        var control = Single(Profile(clause, classOnlyForDeskA: true), Row("L1", "1", "10.00", desk: "A"), Row("R1", "1", "99.00", desk: "A"));
        var skipped = Single(Profile(clause, classOnlyForDeskA: true), Row("L1", "1", "10.00", desk: "B", assetClass: "Bond"), Row("R1", "1", "99.00", desk: "B", assetClass: "Bond"));

        Assert.Equal(FieldOutcome.Break, control.Outcome);
        Assert.Equal(FieldOutcome.Unresolved, skipped.Outcome);
        Assert.Equal(UnresolvedCause.ApplicabilityUnknown, Assert.Single(skipped.Diffs).Cause);
    }

    [Fact]
    public void A_route_on_a_number_routes_a_row_whatever_spelling_the_file_uses()
    {
        var profile = Issue73ReadContractTests.Profile(
            2, Columns, Columns, Fields, TradeSide(), TradeSide(), RoutedPath("\"equals\": 100", Applicable(When("Quantity", "\"equals\": 100"))));
        var (left, right) = Amounts("100.00", "100");

        var result = Run(profile, Table(left), Table(right));

        var entry = Assert.Single(result.Entries);
        Assert.Equal(Alignment.Matched, entry.Alignment);
        Assert.Equal(FieldOutcome.Break, entry.Outcome);
    }

    [Fact]
    public void A_route_leaves_a_row_with_another_number_unrouted()
    {
        var profile = Issue73ReadContractTests.Profile(2, Columns, Columns, Fields, TradeSide(), TradeSide(), RoutedPath("\"equals\": 100", ""));
        var (left, right) = Amounts("100.50", "100.50");

        var result = Run(profile, Table(left), Table(right));

        Assert.DoesNotContain(result.Entries, entry => entry.Alignment is Alignment.Matched);
    }

    // The route and the condition read one cell. With the same operand they take the row and hold for it together.
    [Theory]
    [InlineData("100")]
    [InlineData("100.00")]
    [InlineData("100.0")]
    public void A_route_and_an_applicable_when_with_the_same_operand_agree(string spelling)
    {
        var profile = Issue73ReadContractTests.Profile(
            2, Columns, Columns, Fields, TradeSide(), TradeSide(), RoutedPath("\"equals\": 100", Applicable(When("Quantity", "\"equals\": 100"))));
        var (left, right) = Amounts(spelling, spelling);

        var entry = Assert.Single(Run(profile, Table(left), Table(right)).Entries);

        Assert.Equal(Alignment.Matched, entry.Alignment);
        Assert.Equal("Amount", Assert.Single(entry.Diffs).Field.Name);
    }

    // A text route still routes on text. A symbol is exact text.
    [Fact]
    public void A_route_on_text_routes_the_exact_text()
    {
        var profile = Issue73ReadContractTests.Profile(
            2, Columns, Columns, Fields, TradeSide(), TradeSide(), RoutedPath("\"field\": \"AssetClass\", \"equals\": \"Bond\"", "", routeField: false));
        var (left, right) = Amounts("1", "1");

        Assert.Equal(Alignment.Matched, Assert.Single(Run(profile, Table(left), Table(right)).Entries).Alignment);
    }

    internal static string RoutedPath(string route, string diffFields, bool routeField = true) =>
        "{ \"id\": \"routed\", \"route\": { \"rule\": \"route.byField\", "
        + (routeField ? "\"field\": \"Quantity\", " : "")
        + route + " }, \"passes\": [ { \"id\": \"P1\", \"pass\": \"match.naturalKey\", \"key\": [ \"TradeId\" ] } ], \"diff\": { \"fields\": { " + diffFields + " } } }";

    // A tolerance's condition is read the same way, so 0.05 is granted for a row whose desk quantity is the number it names.
    [Theory]
    [InlineData("100.00", FieldOutcome.WithinTolerance)]
    [InlineData("100", FieldOutcome.WithinTolerance)]
    [InlineData("99", FieldOutcome.Break)]
    public void A_tolerance_condition_on_a_number_grants_the_tolerance_for_every_spelling(string quantity, FieldOutcome expected)
    {
        var tolerance = "\"Amount\": { \"tolerance\": { \"absolute\": 0.05, \"when\": " + When("Quantity", "\"equals\": 100") + " } }";
        var profile = Issue73ReadContractTests.Profile(2, Columns, Fields, TradeSide(), tolerance);

        var entry = Single(profile, Row("L1", quantity, "10.00"), Row("R1", quantity, "10.04"));

        Assert.Equal(expected, entry.Outcome);
    }

    // A rule's own condition is typed too: the rule runs for the number the author names, in any spelling.
    [Theory]
    [InlineData("100.00", FieldOutcome.Break)]
    [InlineData("100", FieldOutcome.Break)]
    [InlineData("7", FieldOutcome.Unresolved)]
    public void A_rule_condition_on_a_number_runs_the_rule_for_every_spelling(string quantity, FieldOutcome expected)
    {
        var side = Issue73ReadContractTests.SideText(
            [KeyRule],
            [Number("Qty", "Quantity"), Issue73ReadContractTests.Call("decimal.parse", "\"from\": \"Amt\", \"to\": \"Amount\"", When("Quantity", "\"equals\": 100"))],
            [],
            []);
        string[] fields = [KeyField, Field("Quantity", "Decimal", "Economic", 2), Field("Amount", "Decimal", "Economic", 2)];
        var profile = Issue73ReadContractTests.Profile(2, Columns, fields, side);

        var (left, right) = Amounts(quantity, quantity);
        var entry = Single(profile, left, right);

        // When the rule does not run, Amount is not written on either side, and an amount nobody wrote is unknown, not equal.
        Assert.Equal(expected, entry.Outcome);
    }
}
