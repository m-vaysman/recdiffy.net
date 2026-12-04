using System.Globalization;
using System.Text.Json;
using RecDiffy.Results;
using RecDiffy.Rules;
using static RecDiffy.Tests.SemanticsGroupAHarness;
using static RecDiffy.Tests.Issue73TypedConditionTests;

namespace RecDiffy.Tests;

// Issue 73, typed operands. A condition or route operand of a format version 2 profile keeps its kind from the profile text
// to the plan, the hash and the written profile, and each operand is checked against what it is compared with when the profile
// compiles. Format version 1 reads and refuses a number operand exactly as it did.
public class Issue73TypedOperandTests
{
    private static ProfileError Only(string json) => SemanticsGroupCHarness.Only(json);

    private static CompiledProfile Compile(string json) => SemanticsGroupCHarness.Compile(json);

    private static WhenClause ConditionOf(string json) =>
        Assert.Single(ProfileDocument.Parse(json).Paths).Diff!.Fields["Amount"].ApplicableWhen!;

    // A clause as the reader holds it: the operand's text is its invariant number, whatever digits the file wrote.
    [Theory]
    [InlineData("100", "100")]
    [InlineData("100.00", "100")]
    [InlineData("100.50", "100.5")]
    [InlineData("0.00", "0")]
    [InlineData("-0.0", "0")]
    [InlineData("1e2", "100")]
    public void A_number_operand_is_read_as_a_number_with_no_trailing_zeros(string written, string text)
    {
        var clause = ConditionOf(Profile(When("Quantity", "\"equals\": " + written)));

        Assert.Equal(text, clause.EqualsValue);
        Assert.Equal(decimal.Parse(text, CultureInfo.InvariantCulture), clause.Numbers!.EqualsValue);
        Assert.Null(clause.Numbers.NotEquals);
        Assert.Null(clause.Numbers.In);
    }

    [Fact]
    public void A_text_operand_has_no_numbers()
    {
        Assert.Null(ConditionOf(Profile(When("AssetClass", "\"equals\": \"100\""))).Numbers);
    }

    [Fact]
    public void Each_item_of_an_in_list_keeps_its_own_kind()
    {
        var clause = ConditionOf(Profile(When("Quantity", "\"in\": [ 100.0, \"\", 200.50 ]")));

        Assert.Equal(["100", "", "200.5"], clause.In, StringComparer.Ordinal);
        Assert.Equal(new decimal?[] { 100m, null, 200.5m }, clause.Numbers!.In);
    }

    [Fact]
    public void A_not_equals_number_is_read_as_a_number()
    {
        var clause = ConditionOf(Profile(When("Quantity", "\"notEquals\": 0.0")));

        Assert.Equal("0", clause.NotEquals);
        Assert.Equal(0m, clause.Numbers!.NotEquals);
    }

    [Fact]
    public void A_route_operand_is_read_as_a_number_in_format_2()
    {
        var json = Issue73ReadContractTests.Profile(2, Columns, Columns, Fields, TradeSide(), TradeSide(), RoutedPath("\"equals\": 100.00", ""));

        var route = Assert.Single(ProfileDocument.Parse(json).Paths).Route;

        Assert.Equal(("100", 100m), (route.EqualsValue, route.EqualsNumber));
    }

    [Fact]
    public void A_number_outside_what_a_decimal_holds_is_refused_with_its_place()
    {
        var error = Assert.Throws<ProfileCompileException>(() => ProfileDocument.Parse(Profile(When("Quantity", "\"equals\": 1e40")))).Errors.Single();

        Assert.Equal("OperandNotDecimal", error.Code);
        Assert.Contains("paths[0].diff.fields.Amount.applicableWhen.equals", error.Message, StringComparison.Ordinal);
    }

    // Format version 1 asks for text as it always did, and a number there throws as it always did.
    [Fact]
    public void A_format_1_profile_still_refuses_an_unquoted_operand_as_before()
    {
        var json = Issue73ReadContractTests.Profile(1, Columns, Fields, TradeSide(), Applicable(When("Quantity", "\"equals\": 100")));

        Assert.Throws<InvalidOperationException>(() => ProfileDocument.Parse(json));
    }

    [Fact]
    public void A_format_1_route_still_ignores_an_unquoted_operand_as_before()
    {
        var json = Issue73ReadContractTests.Profile(1, Columns, Columns, Fields, TradeSide(), TradeSide(), RoutedPath("\"equals\": 100", ""));

        var route = Assert.Single(ProfileDocument.Parse(json).Paths).Route;

        Assert.Null(route.EqualsValue);
        Assert.Null(route.EqualsNumber);
        Assert.Contains(ProfileDocument.Parse(json).Diagnostics, diagnostic => diagnostic.Code == ProfileDiagnosticCodes.WrongType);
    }

    [Fact]
    public void A_quoted_number_on_a_decimal_field_is_refused_and_the_message_says_to_write_0_not_quoted_0()
    {
        var error = Only(Profile(When("Quantity", "\"equals\": \"0\"")));

        Assert.Equal("QuotedNumberOperand", error.Code);
        Assert.Contains("paths[0].diff.fields.Amount.applicableWhen.equals", error.Message, StringComparison.Ordinal);
        Assert.Contains("Write 0, not \"0\".", error.Message, StringComparison.Ordinal);
        Assert.Contains("'Quantity' is a Decimal field", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Text_that_is_not_a_number_on_a_decimal_field_is_refused_the_same_way()
    {
        Assert.Equal("QuotedNumberOperand", Only(Profile(When("Quantity", "\"equals\": \"abc\""))).Code);
        Assert.Equal("QuotedNumberOperand", Only(Profile(When("Quantity", "\"equals\": \" \""))).Code);
    }

    [Fact]
    public void An_unquoted_number_on_a_symbol_field_is_refused_and_says_to_write_it_in_quotes()
    {
        var error = Only(Profile(When("AssetClass", "\"equals\": 100")));

        Assert.Equal("NumberOperandOnTextSubject", error.Code);
        Assert.Contains("paths[0].diff.fields.Amount.applicableWhen.equals", error.Message, StringComparison.Ordinal);
        Assert.Contains("'AssetClass' is a Symbol field", error.Message, StringComparison.Ordinal);
        Assert.Contains("Write it in quotes: \"100\".", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_unquoted_number_on_a_source_column_is_refused()
    {
        var error = Only(Profile(When("Desk", "\"equals\": 7")));

        Assert.Equal("NumberOperandOnTextSubject", error.Code);
        Assert.Contains("'Desk' is a source column", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_operand_with_more_decimals_than_the_field_keeps_is_refused()
    {
        var error = Only(Profile(When("Quantity", "\"equals\": 100.123")));

        Assert.Equal("OperandBeyondScale", error.Code);
        Assert.Contains("paths[0].diff.fields.Amount.applicableWhen.equals", error.Message, StringComparison.Ordinal);
        Assert.Contains("3 decimal places", error.Message, StringComparison.Ordinal);
        Assert.Contains("keeps 2", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_operand_that_only_looks_finer_than_the_field_keeps_is_accepted()
    {
        _ = Compile(Profile(When("Quantity", "\"equals\": 100.100")));
    }

    [Fact]
    public void A_date_field_needs_an_iso_date_as_text()
    {
        var notDate = Only(Profile(When("TradeDate", "\"equals\": \"05/01/2026\"")));
        var number = Only(Profile(When("TradeDate", "\"equals\": 20260105")));

        Assert.Equal("OperandNotDate", notDate.Code);
        Assert.Contains("\"yyyy-MM-dd\"", notDate.Message, StringComparison.Ordinal);
        Assert.Equal("NumberOperandOnTextSubject", number.Code);
        Assert.Contains("'TradeDate' is a Date field", number.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_item_of_an_in_list_is_checked_like_an_operand_and_named_by_its_place()
    {
        var error = Only(Profile(When("Quantity", "\"in\": [ 100, \"200\" ]")));

        Assert.Equal("QuotedNumberOperand", error.Code);
        Assert.Contains("paths[0].diff.fields.Amount.applicableWhen.in[1]", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_empty_text_is_accepted_for_every_subject()
    {
        foreach (var field in new[] { "Quantity", "TradeDate", "AssetClass", "Desk" })
        {
            _ = Compile(Profile(When(field, "\"equals\": \"\"")));
            _ = Compile(Profile(When(field, "\"in\": [ \"\" ]")));
        }
    }

    [Fact]
    public void A_rule_condition_is_checked_and_named_by_its_place()
    {
        var side = Issue73ReadContractTests.SideText(
            [KeyRule],
            [Number("Qty", "Quantity"), Issue73ReadContractTests.Call("decimal.parse", "\"from\": \"Amt\", \"to\": \"Amount\"", When("Quantity", "\"equals\": \"100\""))],
            [],
            []);
        string[] fields = [KeyField, Field("Quantity", "Decimal", "Economic", 2), Field("Amount", "Decimal", "Economic", 2)];

        var errors = SemanticsGroupCHarness.Refusal(Issue73ReadContractTests.Profile(2, Columns, fields, side));

        Assert.Equal(["QuotedNumberOperand", "QuotedNumberOperand"], errors.Select(error => error.Code), StringComparer.Ordinal);
        Assert.Contains("normalization.left.parse[1].when.equals", errors[0].Message, StringComparison.Ordinal);
        Assert.Contains("normalization.right.parse[1].when.equals", errors[1].Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_tolerance_condition_is_checked_and_named_by_its_place()
    {
        var tolerance = "\"Amount\": { \"tolerance\": { \"absolute\": 0.05, \"when\": " + When("Quantity", "\"equals\": \"100\"") + " } }";

        var error = Only(Issue73ReadContractTests.Profile(2, Columns, Fields, TradeSide(), tolerance));

        Assert.Equal("QuotedNumberOperand", error.Code);
        Assert.Contains("paths[0].diff.fields.Amount.tolerance.when.equals", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_route_operand_is_checked_and_named_by_its_place()
    {
        var json = Issue73ReadContractTests.Profile(2, Columns, Columns, Fields, TradeSide(), TradeSide(), RoutedPath("\"equals\": \"100\"", ""));

        var error = Only(json);

        Assert.Equal("QuotedNumberOperand", error.Code);
        Assert.Contains("paths[0].route.equals", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_route_number_beyond_the_fields_scale_is_refused()
    {
        var json = Issue73ReadContractTests.Profile(2, Columns, Columns, Fields, TradeSide(), TradeSide(), RoutedPath("\"equals\": 100.005", ""));

        Assert.Equal("OperandBeyondScale", Only(json).Code);
    }

    // A document built in code can hold a number operand under any format version. Only version 2 reads one.
    [Fact]
    public void A_number_operand_in_a_document_that_is_not_format_2_is_refused()
    {
        var document = ProfileDocument.Parse(Profile(When("Quantity", "\"equals\": 100"))) with { FormatVersion = 1 };

        var errors = Assert.Throws<ProfileCompileException>(() => Reconciler.Compile(document, SemanticsGroupCHarness.Registry)).Errors;

        var error = Assert.Single(errors, candidate => candidate.Code == "NumberOperandNeedsVersion2");
        Assert.Contains("paths[0].diff.fields.Amount.applicableWhen:", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_number_route_in_a_document_that_is_not_format_2_is_refused()
    {
        var json = Issue73ReadContractTests.Profile(2, Columns, Columns, Fields, TradeSide(), TradeSide(), RoutedPath("\"equals\": 100", ""));
        var document = ProfileDocument.Parse(json) with { FormatVersion = 1 };

        var errors = Assert.Throws<ProfileCompileException>(() => Reconciler.Compile(document, SemanticsGroupCHarness.Registry)).Errors;

        Assert.Contains(errors, error => error.Code == "NumberOperandNeedsVersion2" && error.Message.Contains("paths[0].route.equals", StringComparison.Ordinal));
    }

    [Fact]
    public void Two_routes_on_the_same_number_overlap_whatever_spelling_each_uses()
    {
        var paths = RoutedPath("\"equals\": 100", "").Replace("\"routed\"", "\"first\"", StringComparison.Ordinal)
            + ", " + RoutedPath("\"equals\": 100.00", "").Replace("\"routed\"", "\"second\"", StringComparison.Ordinal);

        var error = Only(Issue73ReadContractTests.Profile(2, Columns, Columns, Fields, TradeSide(), TradeSide(), paths));

        Assert.Equal("OverlappingRoute", error.Code);
    }

    [Fact]
    public void Two_routes_on_different_numbers_do_not_overlap()
    {
        var paths = RoutedPath("\"equals\": 100", "").Replace("\"routed\"", "\"first\"", StringComparison.Ordinal)
            + ", " + RoutedPath("\"equals\": 100.5", "").Replace("\"routed\"", "\"second\"", StringComparison.Ordinal);

        _ = Compile(Issue73ReadContractTests.Profile(2, Columns, Columns, Fields, TradeSide(), TradeSide(), paths));
    }

    // The plan and the hash: 100 and 100.00 are one plan.
    [Fact]
    public void The_operands_100_and_100_00_are_the_same_plan_and_hash_alike()
    {
        var whole = Compile(Profile(When("Quantity", "\"equals\": 100")));
        var decimals = Compile(Profile(When("Quantity", "\"equals\": 100.00")));
        var exponent = Compile(Profile(When("Quantity", "\"equals\": 1e2")));

        Assert.Equal(whole.Hash, decimals.Hash);
        Assert.Equal(whole.Hash, exponent.Hash);
        Assert.Equal(PlanHash.Canonical(whole), PlanHash.Canonical(decimals));
    }

    [Fact]
    public void An_in_list_of_numbers_hashes_as_a_set_whatever_the_order_and_spelling()
    {
        var one = Compile(Profile(When("Quantity", "\"in\": [ 100.0, 200.50 ]")));
        var other = Compile(Profile(When("Quantity", "\"in\": [ 200.5, 100.00 ]")));

        Assert.Equal(one.Hash, other.Hash);
    }

    [Fact]
    public void A_different_number_is_a_different_plan_and_a_different_hash()
    {
        Assert.NotEqual(Compile(Profile(When("Quantity", "\"equals\": 100"))).Hash, Compile(Profile(When("Quantity", "\"equals\": 101"))).Hash, StringComparer.Ordinal);
        Assert.NotEqual(Compile(Profile(When("Quantity", "\"equals\": 100"))).Hash, Compile(Profile(When("Quantity", "\"notEquals\": 100"))).Hash, StringComparer.Ordinal);
    }

    // No profile that compiles holds a number and text on one subject, since each subject takes one kind. So the kind is shown
    // in the plan's canonical text, which the hash is the digest of, and in the hash of two profiles that differ in it.
    [Fact]
    public void A_number_operand_and_a_text_operand_are_written_apart_in_the_plan_and_hash_differently()
    {
        var number = Compile(Profile(When("Quantity", "\"equals\": 100")));
        var text = Compile(Profile(When("AssetClass", "\"equals\": \"100\"")));

        Assert.Contains("applicable|Quantity|\\N100||", PlanHash.Canonical(number), StringComparison.Ordinal);
        Assert.Contains("applicable|AssetClass|100||", PlanHash.Canonical(text), StringComparison.Ordinal);
        Assert.DoesNotContain("\\N", PlanHash.Canonical(text), StringComparison.Ordinal);
        Assert.NotEqual(number.Hash, text.Hash, StringComparer.Ordinal);
    }

    [Fact]
    public void A_number_in_an_in_list_is_written_apart_from_text_with_the_same_digits()
    {
        var plan = PlanHash.Canonical(Compile(Profile(When("Quantity", "\"in\": [ 100, \"\" ]"))));

        Assert.Contains("applicable|Quantity|||\\0,\\N100", plan, StringComparison.Ordinal);
    }

    [Fact]
    public void A_number_route_is_written_apart_from_a_text_route_in_the_plan()
    {
        var number = Issue73ReadContractTests.Profile(2, Columns, Columns, Fields, TradeSide(), TradeSide(), RoutedPath("\"equals\": 100", ""));
        var text = Issue73ReadContractTests.Profile(2, Columns, Columns, Fields, TradeSide(), TradeSide(), RoutedPath("\"field\": \"AssetClass\", \"equals\": \"100\"", "", routeField: false));

        Assert.Contains("path|routed|route.byField|Quantity|100|number", PlanHash.Canonical(Compile(number)), StringComparison.Ordinal);
        Assert.Contains("path|routed|route.byField|AssetClass|100\n", PlanHash.Canonical(Compile(text)), StringComparison.Ordinal);
    }

    [Fact]
    public void The_public_plan_shows_the_operand_as_the_number_it_is()
    {
        var plan = Compile(Profile(When("Quantity", "\"equals\": 100.00"))).Plan;

        var condition = plan.Paths[0].Compared.Single(compared => compared.Field.Name == "Amount").ApplicableWhen!;
        Assert.Equal(("100", 100m), (condition.EqualsValue, condition.Numbers!.EqualsValue));
        var serialized = JsonSerializer.Serialize(plan);
        Assert.Contains("\"Numbers\":{\"EqualsValue\":100", serialized, StringComparison.Ordinal);
    }

    [Fact]
    public void A_plan_with_only_text_operands_serializes_no_numbers()
    {
        var plan = Compile(Profile(When("AssetClass", "\"equals\": \"Bond\""))).Plan;

        Assert.DoesNotContain("Numbers", JsonSerializer.Serialize(plan), StringComparison.Ordinal);
        Assert.DoesNotContain("EqualsNumber", JsonSerializer.Serialize(plan), StringComparison.Ordinal);
    }

    // A written profile keeps the kind of each operand: a number is written as a number, and text as text.
    [Fact]
    public void A_profile_round_trip_keeps_the_kind_of_every_operand()
    {
        var json = Issue73ReadContractTests.Profile(
            2, Columns, Columns, Fields, TradeSide(), TradeSide(),
            RoutedPath("\"equals\": 100.00", Applicable(When("Quantity", "\"in\": [ 100.0, \"\", 200.50 ]")) + ", \"Quantity\": { \"tolerance\": { \"absolute\": 0.01, \"when\": " + When("Quantity", "\"notEquals\": 0.0") + " } }"));
        var parsed = ProfileDocument.Parse(json);

        var written = parsed.ToJson();
        var reread = ProfileDocument.Parse(written);

        using var tree = JsonDocument.Parse(written);
        var path = tree.RootElement.GetProperty("paths")[0];
        Assert.Equal(JsonValueKind.Number, path.GetProperty("route").GetProperty("equals").ValueKind);
        var applicable = path.GetProperty("diff").GetProperty("fields").GetProperty("Amount").GetProperty("applicableWhen");
        var inList = applicable.GetProperty("in");
        Assert.Equal([JsonValueKind.Number, JsonValueKind.String, JsonValueKind.Number], Enumerable.Range(0, inList.GetArrayLength()).Select(index => inList[index].ValueKind));
        Assert.Equal(JsonValueKind.Number, path.GetProperty("diff").GetProperty("fields").GetProperty("Quantity").GetProperty("tolerance").GetProperty("when").GetProperty("notEquals").ValueKind);
        Assert.Equal(parsed.Paths[0].Route.EqualsNumber, reread.Paths[0].Route.EqualsNumber);
        Assert.Equal(parsed.Paths[0].Diff!.Fields["Amount"].ApplicableWhen!.Numbers!.In, reread.Paths[0].Diff!.Fields["Amount"].ApplicableWhen!.Numbers!.In);
        Assert.Equal(Compile(json).Hash, Compile(written).Hash);
    }

    [Fact]
    public void A_text_operand_that_looks_like_a_number_is_still_written_as_text()
    {
        var written = ProfileDocument.Parse(Profile(When("AssetClass", "\"equals\": \"100\""))).ToJson();

        using var tree = JsonDocument.Parse(written);
        var applicable = tree.RootElement.GetProperty("paths")[0].GetProperty("diff").GetProperty("fields").GetProperty("Amount").GetProperty("applicableWhen");
        Assert.Equal(JsonValueKind.String, applicable.GetProperty("equals").ValueKind);
    }

    // Format version 1: a quoted numeric operand is compared as the text of the field, as it was. The hash and the result are
    // the ones the profile had before typed conditions, which a base build gave.
    [Fact]
    public void A_format_1_profile_with_a_quoted_number_keeps_its_result_and_its_hash()
    {
        var json = Issue73ReadContractTests.Profile(1, Columns, Fields, TradeSide(), Applicable(When("Quantity", "\"equals\": \"100\"")));
        var amounts = (Left: Row("L1", "100", "10.00"), Right: Row("R1", "100", "99.00"));
        var spelled = (Left: Row("L1", "100.00", "10.00"), Right: Row("R1", "100.00", "99.00"));

        var spelledAsDigits = Run(json, Table(amounts.Left), Table(amounts.Right));
        var spelledWithDecimals = Run(json, Table(spelled.Left), Table(spelled.Right));

        Assert.Equal("Matched/Break Amount:Break:89.00:[]", Describe(spelledAsDigits));
        Assert.Equal("Matched/Exact ", Describe(spelledWithDecimals));
        Assert.Equal(FormatOneHash, Compile(json).Hash);
    }

    private const string FormatOneHash = "4a649e3aaae17d28378094ff9ecfee028425b71e6fffc94f3c7918b6499b028e";

    private static string Row(string id, string quantity, string amount) =>
        $"{id},T1,{quantity},{amount},Bond,A,Bond,2026-01-05";

    private static string Table(string row) => "Id,Ref,Qty,Amt,Kind,Desk,AssetClass,TradeDate\n" + row;

    // The matcher on a row built by hand.
    private static readonly ResolvedRead QuantityField = new(ReadSource.Field, "Quantity", new FieldDeclaration("Quantity", FieldType.Decimal, FieldRole.Economic, 2));

    private static readonly ResolvedRead DesksColumn = new(ReadSource.Column, "Desk", null);

    private static RowContext Quantity(decimal? value) =>
        RowContext.Create("1", Side.Left, new Dictionary<string, object?>(StringComparer.Ordinal) { ["Quantity"] = "never read", ["Desk"] = " house " })
            .Write("Quantity", value is { } number ? CanonicalCell.FromDecimal(number) : CanonicalCell.Null(FieldType.Decimal, EmptyReason.NeverWritten), "test", null, null);

    private static RowContext StatedBlankQuantity() =>
        RowContext.Create("1", Side.Left, new Dictionary<string, object?>(StringComparer.Ordinal) { ["Quantity"] = "" })
            .Write("Quantity", CanonicalCell.Null(FieldType.Decimal, EmptyReason.BlankInSource), "test", null, null);

    [Theory]
    [InlineData("100.00", true)]
    [InlineData("100.0", true)]
    [InlineData("100", true)]
    [InlineData("100.01", false)]
    public void A_number_clause_holds_for_the_decimal_cell_of_that_value(string value, bool holds)
    {
        var when = TypedWhen.Of(new WhenClause("Quantity", "100", null, null) { Numbers = new WhenNumbers(100m, null, null) }, QuantityField);

        Assert.Equal(holds ? Truth.Yes : Truth.No, TypedWhenTruth.Of(when, Quantity(decimal.Parse(value, CultureInfo.InvariantCulture))));
    }

    [Fact]
    public void A_clause_on_an_empty_field_is_unknown_and_never_reads_the_column_of_the_same_name()
    {
        var when = TypedWhen.Of(new WhenClause("Quantity", "never read", null, null), QuantityField);

        Assert.Equal(Truth.Unknown, TypedWhenTruth.Of(when, Quantity(null)));
        Assert.Equal(Truth.Unknown, TypedWhenTruth.Of(when, RowContext.Create("1", Side.Left, new Dictionary<string, object?>(StringComparer.Ordinal) { ["Quantity"] = "never read" })));
    }

    [Fact]
    public void A_clause_that_names_the_empty_text_is_answered_by_a_blank_the_source_states()
    {
        var blank = RowContext.Create("1", Side.Left, new Dictionary<string, object?>(StringComparer.Ordinal))
            .Write("Quantity", CanonicalCell.Null(FieldType.Decimal, EmptyReason.BlankInSource), "test", "", null);
        var isBlank = TypedWhen.Of(new WhenClause("Quantity", "", null, null), QuantityField);
        var notBlank = TypedWhen.Of(new WhenClause("Quantity", null, "", null), QuantityField);
        var number = TypedWhen.Of(new WhenClause("Quantity", null, "0", null) { Numbers = new WhenNumbers(null, 0m, null) }, QuantityField);

        Assert.Equal(Truth.Yes, TypedWhenTruth.Of(isBlank, blank));
        Assert.Equal(Truth.No, TypedWhenTruth.Of(notBlank, blank));
        Assert.Equal(Truth.Unknown, TypedWhenTruth.Of(number, blank));
        Assert.Equal(Truth.Unknown, TypedWhenTruth.Of(isBlank, Quantity(null)));
    }

    [Fact]
    public void A_clause_on_a_column_compares_the_trimmed_text_exactly()
    {
        var row = Quantity(1m);

        Assert.Equal(Truth.Yes, TypedWhenTruth.Of(TypedWhen.Of(new WhenClause("Desk", "house", null, null), DesksColumn), row));
        Assert.Equal(Truth.No, TypedWhenTruth.Of(TypedWhen.Of(new WhenClause("Desk", "House", null, null), DesksColumn), row));
        Assert.Equal(Truth.Yes, TypedWhenTruth.Of(TypedWhen.Of(new WhenClause("Desk", null, null, ["x", "house"]), DesksColumn), row));
        Assert.Equal(Truth.Unknown, TypedWhenTruth.Of(TypedWhen.Of(new WhenClause("Absent", "x", null, null), new ResolvedRead(ReadSource.Column, "Absent", null)), row));
    }

    [Fact]
    public void A_route_takes_a_field_that_holds_the_number_and_a_field_that_holds_nothing_only_for_the_empty_text()
    {
        var number = TypedWhen.OfRoute(new RouteDeclaration("route.byField", "Quantity", "100") { EqualsNumber = 100m }, QuantityField);
        var empty = TypedWhen.OfRoute(new RouteDeclaration("route.byField", "Quantity", ""), QuantityField);

        Assert.True(TypedWhenTruth.Routes(number, Quantity(100.00m)));
        Assert.False(TypedWhenTruth.Routes(number, Quantity(100.5m)));
        Assert.False(TypedWhenTruth.Routes(number, Quantity(null)));
        Assert.False(TypedWhenTruth.Routes(empty, Quantity(null)));
        Assert.True(TypedWhenTruth.Routes(empty, StatedBlankQuantity()));
        Assert.False(TypedWhenTruth.Routes(empty, Quantity(0m)));
    }
}
