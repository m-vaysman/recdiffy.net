using System.Collections.Immutable;
using System.Globalization;
using RecDiffy.Rules;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// Issue 73, the read contract. A format version 2 profile decides at compile what every condition, every rule argument and
// every attribution reads: one source column or one declared field. These tests read the compiled contract. The profiles are
// built from ordinary strings, each declares a culture, and the same text is built as format version 1 where that is the claim.
public class Issue73ReadContractTests
{
    internal static readonly string[] TradeColumns = ["Id", "Ref", "Kind", "Code", "Qty", "Px", "Accrued", "Fee", "Net", "Persp", "Desk"];

    internal static readonly string[] TradeFields =
    [
        KeyField,
        "{ \"name\": \"AssetClass\", \"type\": \"Symbol\", \"role\": \"Identity\" }",
        "{ \"name\": \"Side\", \"type\": \"Symbol\", \"role\": \"Identity\" }",
        Field("Quantity", "Decimal", "Economic", 0),
        Field("Price", "Decimal", "Economic", 6),
        Field("Accrued", "Decimal", "Economic", 2),
        Field("Fees", "Decimal", "Economic", 2),
        Field("NetCash", "Decimal", "Economic", 2),
    ];

    internal const string OnePath = "{ \"id\": \"all\", \"route\": { \"rule\": \"route.all\" }, \"passes\": [ { \"id\": \"P1\", \"pass\": \"match.naturalKey\", \"key\": [ \"TradeId\" ] } ], \"diff\": { \"fields\": { @DIFF@ } } }";

    internal static string Call(string rule, string members, string? when = null) =>
        "{ \"rule\": \"" + rule + "\", " + members + (when is null ? "" : ", \"when\": " + when) + " }";

    internal static string Equal(string field, string value) => "{ \"field\": \"" + field + "\", \"equals\": \"" + value + "\" }";

    internal static string SideText(string[] identify, string[] parse, string[] derive, string[] validate) =>
        "{ \"identify\": [ " + string.Join(", ", identify) + " ], \"parse\": [ " + string.Join(", ", parse) + " ], \"derive\": [ "
        + string.Join(", ", derive) + " ], \"validate\": [ " + string.Join(", ", validate) + " ] }";

    internal static string Listed(string[] columns) => string.Join(", ", columns.Select(name => "\"" + name + "\""));

    internal static string Profile(int version, string[] leftColumns, string[] rightColumns, string[] fields, string left, string right, string paths) =>
        "{ \"formatVersion\": " + version.ToString(CultureInfo.InvariantCulture) + ", \"profileId\": \"issue-73\", \"version\": \"1.0.0\", \"culture\": \"en-US\",\n"
        + "  \"sources\": { \"left\": { \"rowKey\": \"Id\", \"columns\": [ " + Listed(leftColumns) + " ] }, \"right\": { \"rowKey\": \"Id\", \"columns\": [ " + Listed(rightColumns) + " ] } },\n"
        + "  \"fields\": [ " + string.Join(", ", fields) + " ],\n"
        + "  \"normalization\": { \"left\": " + left + ", \"right\": " + right + " },\n"
        + "  \"paths\": [ " + paths + " ]\n}";

    internal static string Profile(int version, string[] columns, string[] fields, string side, string diffFields = "") =>
        Profile(version, columns, columns, fields, side, side, OnePath.Replace("@DIFF@", diffFields, StringComparison.Ordinal));

    // A trade profile that uses every kind of read: a condition on a field and one on a column, column arguments, field
    // arguments, arguments that may be either, a rule that rewrites its target, two diff conditions and an attribution.
    internal static string Trade(int version) => Profile(
        version,
        TradeColumns,
        TradeFields,
        SideText(
            [KeyRule, Symbol("Kind", "AssetClass")],
            [
                Call("decimal.parse", "\"from\": \"Px\", \"to\": \"Price\"", Equal("AssetClass", "Equity")),
                Call("price.from32nds", "\"from\": \"Px\", \"to\": \"Price\"", Equal("AssetClass", "Bond")),
                Number("Accrued", "Accrued"),
                Call("decimal.parse", "\"from\": \"Fee\", \"to\": \"Fees\"", "{ \"field\": \"Desk\", \"notEquals\": \"HOUSE\" }"),
                Number("Net", "NetCash"),
            ],
            [
                Call("quantity.absolute", "\"from\": \"Qty\", \"to\": \"Quantity\""),
                Call("side.resolve", "\"code\": \"Code\", \"quantity\": \"Qty\""),
                Call("cash.toPerspective", "\"to\": \"NetCash\", \"perspective\": \"Persp\", \"invertWhen\": \"Client\""),
            ],
            [Call("required.present", "\"fields\": [ \"Quantity\", \"Price\" ]")]),
        NetCashDiff + ", \"Accrued\": { \"tolerance\": { \"absolute\": 0.01, \"when\": { \"field\": \"Desk\", \"notEquals\": \"HOUSE\" } }, \"applicableWhen\": " + Equal("AssetClass", "Bond") + " }");

    internal static CompiledProfile Compile(string json) => SemanticsGroupCHarness.Compile(json);

    internal static RuleReads Reads(CompiledProfile compiled, Side side, string ruleId, int occurrence = 0)
    {
        var rules = side is Side.Left ? compiled.LeftRules : compiled.RightRules;
        var index = rules.Select((rule, at) => (rule.Rule.RuleId, at)).Where(entry => entry.RuleId == ruleId).ElementAt(occurrence).at;
        return compiled.Reads!.For(side)[index];
    }

    private static string Text(RuleRead read) =>
        $"{read.Argument ?? "-"}={read.Read.Source}:{read.Read.Name}:{read.Read.Field?.Type.ToString() ?? "-"}:{(read.WrittenEarlier ? "written" : "unwritten")}";

    private static string[] Texts(RuleReads reads) => [.. reads.Reads!.Value.Select(Text)];

    private static string Writes(RuleReads reads) => $"{reads.WritesType?.ToString() ?? "-"}:{reads.WritesNumber?.ToString() ?? "-"}";

    [Fact]
    public void A_rule_that_reads_a_field_an_earlier_rule_wrote_reads_a_field()
    {
        string[] fields = [KeyField, Field("Signed", "Decimal", "Economic", 0), Field("Quantity", "Decimal", "Economic", 0)];
        var side = SideText([KeyRule], [Number("Qty", "Signed")], [Call("quantity.absolute", "\"from\": \"Signed\", \"to\": \"Quantity\"")], []);

        var compiled = Compile(Profile(2, ["Id", "Ref", "Qty"], fields, side));

        var read = Assert.Single(Reads(compiled, Side.Left, "quantity.absolute").Reads!.Value);
        Assert.Equal("from", read.Argument);
        Assert.Equal(ReadSource.Field, read.Read.Source);
        Assert.Equal("Signed", read.Read.Name);
        Assert.Equal(FieldType.Decimal, read.Read.Field!.Type);
        Assert.True(read.WrittenEarlier);
        Assert.Equal(new ReadPlan("Signed", ReadSource.Field, FieldType.Decimal, 0), read.Read.Plan);
    }

    [Fact]
    public void A_name_that_is_a_listed_column_and_a_declared_field_is_one_of_them_for_each_kind_of_read()
    {
        string[] fields = [KeyField, "{ \"name\": \"Kind\", \"type\": \"Symbol\", \"role\": \"Identity\" }", Field("Amount", "Decimal", "Economic", 2), Field("Quantity", "Decimal", "Economic", 0)];
        var side = SideText(
            [KeyRule, Symbol("Kind", "Kind")],
            [Call("decimal.parse", "\"from\": \"Amount\", \"to\": \"Amount\"", Equal("Kind", "Bond"))],
            [Call("quantity.absolute", "\"from\": \"Amount\", \"to\": \"Quantity\"")],
            [Call("required.present", "\"fields\": [ \"Amount\" ]")]);
        var diff = "\"Amount\": { \"tolerance\": { \"absolute\": 0.01, \"when\": " + Equal("Kind", "Bond") + " }, \"applicableWhen\": " + Equal("Kind", "Bond") + " }";

        var compiled = Compile(Profile(2, ["Id", "Ref", "Kind", "Amount"], fields, side, diff));

        // A condition names the declared field.
        var parse = Reads(compiled, Side.Left, "decimal.parse");
        Assert.Equal("-=Field:Kind:Symbol:written", Text(parse.Condition!));
        // A column argument names the column.
        Assert.Equal(["from=Column:Amount:-:unwritten"], Texts(parse));
        // An argument that may be either names the column, because the side lists it.
        Assert.Equal(["from=Column:Amount:-:unwritten"], Texts(Reads(compiled, Side.Left, "quantity.absolute")));
        // A field argument names the field.
        Assert.Equal(["fields=Field:Amount:Decimal:written"], Texts(Reads(compiled, Side.Left, "required.present")));
        // A condition on a compared field names the declared field too.
        var compared = compiled.Reads!.Paths[0].Compared["Amount"];
        Assert.Equal(new ReadPlan("Kind", ReadSource.Field, FieldType.Symbol, null), compared.ApplicableWhen!.Plan);
        Assert.Equal(new ReadPlan("Kind", ReadSource.Field, FieldType.Symbol, null), compared.ToleranceWhen!.Plan);
    }

    [Fact]
    public void An_argument_that_may_be_either_is_decided_for_each_side_from_the_columns_that_side_lists()
    {
        string[] fields = [KeyField, Field("Signed", "Decimal", "Economic", 0), Field("Quantity", "Decimal", "Economic", 0)];
        var side = SideText([KeyRule], [Number("Qty", "Signed")], [Call("quantity.absolute", "\"from\": \"Signed\", \"to\": \"Quantity\"")], []);
        var json = Profile(2, ["Id", "Ref", "Qty", "Signed"], ["Id", "Ref", "Qty"], fields, side, side, OnePath.Replace("@DIFF@", "", StringComparison.Ordinal));

        var compiled = Compile(json);

        Assert.Equal(["from=Column:Signed:-:unwritten"], Texts(Reads(compiled, Side.Left, "quantity.absolute")));
        Assert.Equal(["from=Field:Signed:Decimal:written"], Texts(Reads(compiled, Side.Right, "quantity.absolute")));
    }

    [Fact]
    public void A_condition_on_a_name_that_is_only_a_listed_column_reads_the_column()
    {
        var compiled = Compile(Trade(2));

        var fee = Reads(compiled, Side.Left, "decimal.parse", 2);
        Assert.Equal("-=Column:Desk:-:unwritten", Text(fee.Condition!));
        Assert.Equal(new ReadPlan("Desk", ReadSource.Column, null, null), compiled.Reads!.Paths[0].Compared["Accrued"].ToleranceWhen!.Plan);
    }

    [Fact]
    public void A_condition_on_a_declared_field_that_no_earlier_rule_writes_still_names_the_field()
    {
        string[] fields = [KeyField, "{ \"name\": \"Kind\", \"type\": \"Symbol\", \"role\": \"Identity\" }", Field("Amount", "Decimal", "Economic", 2)];
        var side = SideText([KeyRule], [Call("decimal.parse", "\"from\": \"Amt\", \"to\": \"Amount\"", Equal("Kind", "Bond"))], [], []);

        var compiled = Compile(Profile(2, ["Id", "Ref", "Kind", "Amt"], fields, side));

        Assert.Equal("-=Field:Kind:Symbol:unwritten", Text(Reads(compiled, Side.Left, "decimal.parse").Condition!));
    }

    [Fact]
    public void Every_read_of_a_trade_profile_is_decided_with_its_side_and_its_type()
    {
        var compiled = Compile(Trade(2));

        foreach (var side in new[] { Side.Left, Side.Right })
        {
            Assert.Equal(compiled.LeftRules.Count, compiled.Reads!.For(side).Length);
            Assert.Equal(["from=Column:Ref:-:unwritten"], Texts(Reads(compiled, side, "symbol.map")));
            Assert.Equal("-=Field:AssetClass:Symbol:written", Text(Reads(compiled, side, "price.from32nds").Condition!));
            Assert.Equal(["from=Column:Px:-:unwritten"], Texts(Reads(compiled, side, "price.from32nds")));
            Assert.Equal(["from=Column:Qty:-:unwritten"], Texts(Reads(compiled, side, "quantity.absolute")));
            Assert.Equal(["code=Column:Code:-:unwritten", "quantity=Column:Qty:-:unwritten", "asset=Field:AssetClass:Symbol:written"], Texts(Reads(compiled, side, "side.resolve")));
            Assert.Equal(["perspective=Column:Persp:-:unwritten", "to=Field:NetCash:Decimal:written"], Texts(Reads(compiled, side, "cash.toPerspective")));
            Assert.Equal(["fields=Field:Quantity:Decimal:written", "fields=Field:Price:Decimal:written"], Texts(Reads(compiled, side, "required.present")));
        }

        Assert.Equal("Decimal:Source", Writes(Reads(compiled, Side.Left, "decimal.parse")));
        Assert.Equal("Decimal:Source", Writes(Reads(compiled, Side.Left, "price.from32nds")));
        Assert.Equal("Decimal:Source", Writes(Reads(compiled, Side.Left, "quantity.absolute")));
        Assert.Equal("Decimal:Derived", Writes(Reads(compiled, Side.Left, "cash.toPerspective")));
        Assert.Equal("Symbol:-", Writes(Reads(compiled, Side.Left, "side.resolve")));
        Assert.Equal("-:-", Writes(Reads(compiled, Side.Left, "required.present")));
    }

    [Fact]
    public void An_attribution_reads_the_fields_it_declares_and_a_route_reads_its_field()
    {
        var paths = string.Join(", ", new[] { "Bond", "Equity" }.Select(kind =>
            "{ \"id\": \"" + kind + "\", \"route\": { \"rule\": \"route.byField\", \"field\": \"AssetClass\", \"equals\": \"" + kind + "\" }, \"passes\": [ { \"id\": \"P1\", \"pass\": \"match.naturalKey\", \"key\": [ \"TradeId\" ] } ], \"diff\": { \"fields\": { " + NetCashDiff + ", \"Fees\": { \"attributed\": \"trading.proRataToQuantity\" } } } }"));
        var trade = Trade(2);
        var json = trade[..trade.IndexOf("\"paths\"", StringComparison.Ordinal)] + "\"paths\": [ " + paths + " ]\n}";

        var compiled = Compile(json);

        Assert.Equal(2, compiled.Reads!.Paths.Length);
        foreach (var path in compiled.Reads.Paths)
        {
            Assert.Equal(new ReadPlan("AssetClass", ReadSource.Field, FieldType.Symbol, null), path.Route!.Plan);
            Assert.Equal(
                ["Term:Quantity:Decimal", "Term:Price:Decimal", "Term:Accrued:Decimal", "Term:Fees:Decimal", "Selector:AssetClass:Symbol", "Selector:Side:Symbol"],
                path.Compared["NetCash"].Inputs!.Value.Select(input => $"{input.Role}:{input.Read.Name}:{input.Read.Field!.Type}"), StringComparer.Ordinal);
            Assert.Equal(["Term:Quantity:Decimal"], path.Compared["Fees"].Inputs!.Value.Select(input => $"{input.Role}:{input.Read.Name}:{input.Read.Field!.Type}"), StringComparer.Ordinal);
            Assert.All(path.Compared.Values.SelectMany(compared => compared.Inputs!.Value), input => Assert.Equal(ReadSource.Field, input.Read.Source));
        }
    }

    // The compiler already refuses an attribution whose root is not declared, and the roots of trading.netCash are Quantity
    // and Price. This package makes the other inputs known. It does not refuse one the profile does not declare: that is the
    // attribution gate.
    [Fact]
    public void An_attribution_input_that_is_not_a_declared_field_is_recorded_without_a_declaration()
    {
        string[] fields = [KeyField, Field("Quantity", "Decimal", "Economic", 0), Field("Price", "Decimal", "Economic", 6), Field("NetCash", "Decimal", "Economic", 2)];
        var side = SideText([KeyRule], [Number("Qty", "Quantity"), Number("Px", "Price"), Number("Net", "NetCash")], [], []);

        var compiled = Compile(Profile(2, ["Id", "Ref", "Qty", "Px", "Net"], fields, side, NetCashDiff));

        var inputs = compiled.Reads!.Paths[0].Compared["NetCash"].Inputs!.Value;
        Assert.Equal(["Quantity", "Price"], inputs.Where(input => input.Read.Field is not null).Select(input => input.Read.Name), StringComparer.Ordinal);
        Assert.Equal(["Accrued", "Fees", "AssetClass", "Side"], inputs.Where(input => input.Read.Field is null).Select(input => input.Read.Name), StringComparer.Ordinal);
        var planned = compiled.Plan.Paths[0].Compared.Single(compared => compared.Field.Name == "NetCash").AttributionInputs!;
        Assert.Equal(new ReadPlan("Fees", ReadSource.Field, null, null), planned.Single(input => input.Read.Name == "Fees").Read);
    }

    [Fact]
    public void A_rule_is_built_knowing_the_columns_its_side_lists()
    {
        var schema = new FieldSchema([new FieldDeclaration("Signed", FieldType.Decimal, FieldRole.Economic, 0)]);
        var listing = RuleSettings.Invariant(MidpointMode.ToEven) with { Columns = ImmutableHashSet.Create(StringComparer.Ordinal, "Qty", "Signed") };
        var silent = RuleSettings.Invariant(MidpointMode.ToEven) with { Columns = ImmutableHashSet.Create(StringComparer.Ordinal, "Qty") };

        Assert.Equal(ReadSource.Column, listing.Read(ReadTarget.ColumnElseField, "Signed", schema)!.Source);
        Assert.Equal(ReadSource.Field, silent.Read(ReadTarget.ColumnElseField, "Signed", schema)!.Source);
        Assert.Equal(ReadSource.Field, listing.Read(ReadTarget.Field, "Signed", schema)!.Source);
        Assert.Null(silent.Read(ReadTarget.Column, "Signed", schema));
        Assert.Null(silent.Read(ReadTarget.ColumnElseField, "Neither", schema));
        Assert.Null(RuleSettings.Invariant(MidpointMode.ToEven).Read(ReadTarget.ColumnElseField, "Signed", schema));
    }

    [Fact]
    public void A_format_1_profile_has_no_read_contract()
    {
        var compiled = Compile(Trade(1));

        Assert.Equal(1, compiled.FormatVersion);
        Assert.Null(compiled.Reads);
    }
}
