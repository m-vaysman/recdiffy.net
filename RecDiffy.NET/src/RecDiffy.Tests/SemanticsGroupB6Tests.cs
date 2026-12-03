using System.Text.Json;
using RecDiffy.Rules;
using RecDiffy.RulePacks.Trading;

namespace RecDiffy.Tests;

// B6: the compiled plan is public. The plan is read from the compiled model, so each assertion here states what the
// engine will run, and none reads the profile text.
public class SemanticsGroupB6Tests
{
    private const string Fields = """
        { "name": "TradeId", "type": "Symbol", "role": "Key" },
        { "name": "Action", "type": "Symbol", "role": "Lifecycle" },
        { "name": "Target", "type": "Symbol", "role": "Lifecycle" },
        { "name": "Cpty", "type": "Symbol", "role": "Identity" },
        { "name": "PkgRef", "type": "Identifier", "role": "Package" },
        { "name": "LegRole", "type": "Symbol", "role": "Package" },
        { "name": "Price", "type": "Decimal", "role": "Economic", "scale": 2 },
        { "name": "Qty", "type": "Decimal", "role": "Economic", "scale": 0 },
        { "name": "Net", "type": "Decimal", "role": "Economic", "scale": 2 },
        { "name": "Day", "type": "Date", "role": "Economic" },
        { "name": "Memo", "type": "Text", "role": "Text" }
        """;

    private const string LeftRules = """
        {
          "identify": [
            { "rule": "symbol.map", "from": "Ref", "to": "TradeId" },
            { "rule": "symbol.map", "from": "Act", "to": "Action" },
            { "rule": "symbol.map", "from": "Tgt", "to": "Target" },
            { "rule": "symbol.map", "from": "Cp", "to": "Cpty" },
            { "rule": "identifier.map", "from": "Pkg", "to": "PkgRef", "scheme": "ID" },
            { "rule": "symbol.map", "from": "Leg", "to": "LegRole" }
          ],
          "parse": [
            { "rule": "decimal.parse", "from": "Px", "to": "Price", "when": { "field": "Kind", "equals": "Bond" } },
            { "rule": "decimal.parse", "from": "Px", "to": "Price", "when": { "field": "Kind", "notEquals": "Bond" } },
            { "rule": "decimal.parse", "from": "Q", "to": "Qty" },
            { "rule": "decimal.parse", "from": "Nt", "to": "Net" },
            { "rule": "date.parse", "from": "Dt", "to": "Day", "formats": [ "yyyy-MM-dd" ] }
          ],
          "validate": [ { "rule": "required.present", "fields": [ "Qty" ] } ]
        }
        """;

    private const string RightRules = """
        {
          "identify": [
            { "rule": "symbol.map", "from": "Ref", "to": "TradeId" },
            { "rule": "symbol.map", "from": "Act", "to": "Action" },
            { "rule": "symbol.map", "from": "Tgt", "to": "Target" },
            { "rule": "symbol.map", "from": "Cp", "to": "Cpty" },
            { "rule": "identifier.map", "from": "Pkg", "to": "PkgRef", "scheme": "ID" },
            { "rule": "symbol.map", "from": "Leg", "to": "LegRole" }
          ],
          "parse": [
            { "rule": "decimal.parse", "from": "Px", "to": "Price" },
            { "rule": "decimal.parse", "from": "Q", "to": "Qty" },
            { "rule": "decimal.parse", "from": "Nt", "to": "Net" },
            { "rule": "date.parse", "from": "Dt", "to": "Day", "formats": [ "yyyy-MM-dd" ] }
          ]
        }
        """;

    private const string Consolidation = """
        "consolidation": {
          "left": {
            "lifecycle": { "action": "Action", "target": "Target", "scope": "Cpty", "corrPointsAt": "CORR" },
            "packages": [ {
              "link": "PkgRef",
              "role": "LegRole",
              "requiredRoles": [ "PAY", "REC" ],
              "aggregate": { "Qty": "Sum", "Price": "FromRole(PAY)", "Net": "DifferenceByRole(PAY,REC)", "Day": "Same" }
            } ]
          }
        },
        """;

    private const string Paths = """
        "paths": [ {
          "id": "all",
          "route": { "rule": "route.all" },
          "passes": [
            { "id": "P1", "pass": "match.naturalKey", "key": [ "TradeId" ] },
            { "id": "G1", "pass": "match.groupSum", "block": [ "Cpty" ], "conserve": [ "Qty" ], "many": "right", "maxGroupSize": 6 }
          ],
          "diff": { "fields": {
            "Price": { "tolerance": { "absolute": 0.01, "relative": 0.001 }, "applicableWhen": { "field": "Cpty", "notEquals": "X" } },
            "Day": { "tolerance": { "days": 2 } }
          } }
        } ]
        """;

    private static string Profile(string root = "", string left = LeftRules, string right = RightRules, string consolidation = Consolidation, string paths = Paths) =>
        "{ \"formatVersion\": 1, \"profileId\": \"b6\", \"version\": \"1.0.0\", \"culture\": \"\",\n"
        + root
        + "  \"sources\": { \"left\": { \"rowKey\": \"Id\", \"columns\": [ \"Id\", \"Ref\", \"Act\", \"Tgt\", \"Cp\", \"Pkg\", \"Leg\", \"Px\", \"Q\", \"Nt\", \"Dt\", \"Kind\" ] }, \"right\": { \"rowKey\": \"Id\" } },\n"
        + "  \"fields\": [ " + Fields + " ],\n"
        + "  \"normalization\": { \"left\": " + left + ", \"right\": " + right + " },\n"
        + consolidation + "\n"
        + paths + "\n}";

    private static CompiledProfile Compile(string json) =>
        Reconciler.Compile(ProfileDocument.Parse(json), TradingRulePack.AddTo(RuleRegistry.CreateCore()));

    [Fact]
    public void The_plan_states_each_sides_rules_in_the_order_they_run_with_what_each_reads_and_writes()
    {
        var plan = Compile(Profile()).Plan;

        Assert.Equal(
            ["symbol.map", "symbol.map", "symbol.map", "symbol.map", "identifier.map", "symbol.map", "decimal.parse", "decimal.parse", "decimal.parse", "decimal.parse", "date.parse", "required.present"],
            plan.Left.Rules.Select(rule => rule.RuleId),
            StringComparer.Ordinal);
        Assert.Equal(
            [RulePhase.Identify, RulePhase.Identify, RulePhase.Identify, RulePhase.Identify, RulePhase.Identify, RulePhase.Identify, RulePhase.Parse, RulePhase.Parse, RulePhase.Parse, RulePhase.Parse, RulePhase.Parse, RulePhase.Validate],
            plan.Left.Rules.Select(rule => rule.Phase));
        Assert.Equal(10, plan.Right.Rules.Count);

        var first = plan.Left.Rules[0];
        Assert.Equal(["TradeId"], first.Writes);
        Assert.Equal(["Ref"], first.ReadsColumns.Names);
        Assert.True(first.ReadsColumns.IsKnown);
        Assert.Empty(first.ReadsFields);
        Assert.Null(first.Condition);
        Assert.Equal("Ref", first.Call.Strings["from"], StringComparer.Ordinal);

        var date = plan.Left.Rules[10];
        Assert.Equal(["Day"], date.Writes);
        Assert.Equal(["Dt"], date.ReadsColumns.Names);
        Assert.Equal(["yyyy-MM-dd"], date.Call.Lists["formats"]);

        var required = plan.Left.Rules[11];
        Assert.Equal(["Qty"], required.ReadsFields);
        Assert.Empty(required.ReadsColumns.Names);
        Assert.True(required.ReadsColumns.IsKnown);
    }

    [Fact]
    public void The_plan_states_each_rules_condition_and_the_right_side_has_none()
    {
        var plan = Compile(Profile()).Plan;

        Assert.Equal(new WhenClause("Kind", "Bond", null, null), plan.Left.Rules[6].Condition);
        Assert.Equal(new WhenClause("Kind", null, "Bond", null), plan.Left.Rules[7].Condition);
        Assert.Null(plan.Left.Rules[8].Condition);
        Assert.All(plan.Right.Rules, rule => Assert.Null(rule.Condition));
    }

    [Fact]
    public void The_plan_states_the_lifecycle_with_its_defaults_and_its_older_name()
    {
        var plan = Compile(Profile()).Plan;

        Assert.Equal(new ConsolidationLifecycle("Action", "Target", "Cpty", "CORR"), plan.Left.Lifecycle);
        Assert.Null(plan.Right.Lifecycle);
        Assert.Empty(plan.Right.Packages);
    }

    [Fact]
    public void The_plan_states_the_package_and_each_aggregator_as_compiled()
    {
        var package = Assert.Single(Compile(Profile()).Plan.Left.Packages);

        Assert.Equal("PkgRef", package.LinkField, StringComparer.Ordinal);
        Assert.Equal("LegRole", package.RoleField, StringComparer.Ordinal);
        Assert.Equal(["PAY", "REC"], package.RequiredRoles);
        Assert.Equal(
            [
                new ConsolidationAggregator("Qty", AggregatorKind.Sum, null, null),
                new ConsolidationAggregator("Price", AggregatorKind.FromRole, "PAY", null),
                new ConsolidationAggregator("Net", AggregatorKind.DifferenceByRole, "PAY", "REC"),
                new ConsolidationAggregator("Day", AggregatorKind.Same, null, null),
            ],
            package.Aggregators);
    }

    [Fact]
    public void A_lifecycle_and_package_left_at_their_defaults_state_the_defaults()
    {
        var json = Profile(consolidation: """
            "consolidation": { "left": { "lifecycle": { "action": "Action", "target": "Target", "scope": "Cpty" }, "packages": [ { "link": "PkgRef", "role": "LegRole" } ] } },
            """);

        var left = Compile(json).Plan.Left;

        Assert.Equal("CANC", left.Lifecycle!.CorrTarget, StringComparer.Ordinal);
        Assert.Empty(Assert.Single(left.Packages).Aggregators);
        Assert.Empty(left.Packages[0].RequiredRoles);
    }

    [Fact]
    public void The_plan_states_the_passes_in_order_with_keys_group_and_conserve_fields()
    {
        var path = Assert.Single(Compile(Profile()).Plan.Paths);

        Assert.Equal("all", path.Id, StringComparer.Ordinal);
        Assert.Equal("route.all", path.Route.Rule, StringComparer.Ordinal);
        Assert.Equal(["P1", "G1"], path.Passes.Select(pass => pass.Id), StringComparer.Ordinal);
        var pair = path.Passes[0];
        Assert.Equal(["TradeId"], pair.Key);
        Assert.Equal(["TradeId"], pair.BucketFields);
        Assert.Null(pair.Many);
        Assert.Equal(SearchLimits.Default.MaxGroupSize, pair.MaxGroupSize);
        var group = path.Passes[1];
        Assert.Empty(group.Key);
        Assert.Equal(["Cpty"], group.Block);
        Assert.Equal(["Qty"], group.Conserve);
        Assert.Equal(["Cpty"], group.BucketFields);
        Assert.Equal(Side.Right, group.Many);
        Assert.Equal(6, group.MaxGroupSize);
    }

    [Fact]
    public void A_shared_reference_pass_with_no_key_states_the_default_key_and_the_profiles_group_limit()
    {
        var fields = """
            { "name": "Counterparty", "type": "Symbol", "role": "Key" },
            { "name": "TradeRef", "type": "Symbol", "role": "Key" },
            { "name": "Qty", "type": "Decimal", "role": "Economic", "scale": 0 }
            """;
        var side = """
            { "identify": [ { "rule": "symbol.map", "from": "Cp", "to": "Counterparty" }, { "rule": "symbol.map", "from": "Tr", "to": "TradeRef" } ],
              "parse": [ { "rule": "decimal.parse", "from": "Q", "to": "Qty" } ] }
            """;
        var json = "{ \"formatVersion\": 1, \"profileId\": \"b6-shared\", \"version\": \"1.0.0\", \"culture\": \"\",\n"
            + "  \"limits\": { \"maxGroupSize\": 5 },\n"
            + "  \"sources\": { \"left\": { \"rowKey\": \"Id\" }, \"right\": { \"rowKey\": \"Id\" } },\n"
            + "  \"fields\": [ " + fields + " ],\n"
            + "  \"normalization\": { \"left\": " + side + ", \"right\": " + side + " },\n"
            + "  \"paths\": [ { \"id\": \"all\", \"route\": { \"rule\": \"route.all\" }, \"passes\": [ { \"id\": \"S1\", \"pass\": \"match.sharedRef\", \"maxGroupSize\": 3 } ] } ]\n}";

        var pass = Assert.Single(Assert.Single(Compile(json).Plan.Paths).Passes);

        Assert.Equal(["Counterparty", "TradeRef"], pass.Key);
        Assert.Equal(["Counterparty", "TradeRef"], pass.BucketFields);
        Assert.Equal(5, pass.MaxGroupSize);
    }

    [Fact]
    public void The_plan_states_every_compared_field_with_its_tolerance_condition_and_attribution()
    {
        var compared = Assert.Single(Compile(Profile()).Plan.Paths).Compared;

        Assert.Equal(["TradeId", "Price", "Qty", "Net", "Day"], compared.Select(field => field.Field.Name), StringComparer.Ordinal);
        var price = compared[1];
        Assert.Equal("AbsoluteOrRelative", price.Tolerance.Kind, StringComparer.Ordinal);
        Assert.Equal(0.01m, price.Tolerance.Absolute);
        Assert.Equal(0.001m, price.Tolerance.Relative);
        Assert.Equal(new WhenClause("Cpty", null, "X", null), price.ApplicableWhen);
        Assert.Null(price.Attribution);
        Assert.Equal("Exact", compared[2].Tolerance.Kind, StringComparer.Ordinal);
        Assert.Equal(2, compared[4].Tolerance.Days);
    }

    [Fact]
    public void The_plan_states_the_declared_columns_and_the_row_key_of_each_side()
    {
        var plan = Compile(Profile()).Plan;

        Assert.Equal(["Id", "Ref", "Act", "Tgt", "Cp", "Pkg", "Leg", "Px", "Q", "Nt", "Dt", "Kind"], plan.Left.DeclaredColumns);
        Assert.Null(plan.Right.DeclaredColumns);
        Assert.Equal("Id", plan.Left.RowKey, StringComparer.Ordinal);
        Assert.Equal("left", plan.Left.Name, StringComparer.Ordinal);
        Assert.Same(plan.Right, plan.For(Side.Right));
    }

    [Fact]
    public void A_side_that_declares_columns_states_them_whether_or_not_the_other_side_does()
    {
        var json = Profile().Replace("\"right\": { \"rowKey\": \"Id\" } }", "\"right\": { \"rowKey\": \"Id\", \"columns\": [ \"Id\", \"Ref\", \"Act\", \"Tgt\", \"Cp\", \"Pkg\", \"Leg\", \"Px\", \"Q\", \"Nt\", \"Dt\" ] } }", StringComparison.Ordinal);

        var plan = Compile(json).Plan;

        Assert.Equal("Id", plan.Right.DeclaredColumns![0], StringComparer.Ordinal);
        Assert.Equal(11, plan.Right.DeclaredColumns!.Count);
        Assert.Equal(12, plan.Left.DeclaredColumns!.Count);
    }

    [Fact]
    public void The_plan_is_one_instance_for_one_compiled_profile()
    {
        var compiled = Compile(Profile());

        Assert.Same(compiled.Plan, compiled.Plan);
    }

    [Fact]
    public void A_rule_the_engine_does_not_ship_reads_unknown_columns_and_not_an_empty_list()
    {
        var registry = RuleRegistry.CreateCore().Register("custom.touch", RulePhase.Derive, ["to"], (call, _, _) => new TouchRule(call.Strings["to"]));
        var left = LeftRules.Replace("\"validate\": [", "\"derive\": [ { \"rule\": \"custom.touch\", \"to\": \"Memo\" } ], \"validate\": [", StringComparison.Ordinal);
        var plan = Reconciler.Compile(ProfileDocument.Parse(Profile(left: left)), registry).Plan;

        var custom = plan.Left.Rules.Single(rule => rule.RuleId == "custom.touch");

        Assert.False(custom.ReadsColumns.IsKnown);
        Assert.Empty(custom.ReadsColumns.Names);
        Assert.Equal(["Memo"], custom.Writes);
        Assert.True(plan.Left.Rules.Where(rule => rule.RuleId != "custom.touch").All(rule => rule.ReadsColumns.IsKnown));
    }

    [Fact]
    public void A_trading_rule_states_the_extra_columns_it_reads()
    {
        var fields = """
            { "name": "TradeId", "type": "Symbol", "role": "Key" },
            { "name": "Side", "type": "Symbol", "role": "Identity" },
            { "name": "AssetClass", "type": "Symbol", "role": "Identity" },
            { "name": "Quantity", "type": "Decimal", "role": "Economic", "scale": 0 }
            """;
        var side = """
            { "identify": [ { "rule": "symbol.map", "from": "Ref", "to": "TradeId" }, { "rule": "symbol.map", "from": "Kind", "to": "AssetClass" } ],
              "parse": [ { "rule": "decimal.parse", "from": "Qty", "to": "Quantity" } ],
              "derive": [ { "rule": "side.resolve", "code": "SideCode", "quantity": "Qty", "perspective": "Persp" } ] }
            """;

        var json = "{ \"formatVersion\": 1, \"profileId\": \"b6-trading\", \"version\": \"1.0.0\", \"culture\": \"en-US\",\n"
            + "  \"sources\": { \"left\": { \"rowKey\": \"Id\" }, \"right\": { \"rowKey\": \"Id\" } },\n"
            + "  \"fields\": [ " + fields + " ],\n"
            + "  \"normalization\": { \"left\": " + side + ", \"right\": " + side + " },\n"
            + "  \"paths\": [ { \"id\": \"all\", \"route\": { \"rule\": \"route.all\" }, \"passes\": [ { \"id\": \"P1\", \"pass\": \"match.naturalKey\", \"key\": [ \"TradeId\" ] } ] } ]\n}";
        var resolve = Compile(json).Plan.Left.Rules.Single(rule => rule.RuleId == "side.resolve");

        Assert.True(resolve.ReadsColumns.IsKnown);
        Assert.Equal(["SideCode", "Qty", "Persp"], resolve.ReadsColumns.Names);
    }

    [Fact]
    public void Two_profiles_that_differ_only_by_what_the_reader_ignores_have_the_same_plan()
    {
        var plain = Profile();
        var noisy = Profile(root: "  \"rulePacks\": [ \"x\" ],\n", paths: Paths.Replace("\"diff\": { \"fields\": {", "\"note\": \"ignored\", \"diff\": { \"fields\": {", StringComparison.Ordinal))
            .Replace("\"corrPointsAt\": \"CORR\"", "\"corrPointsAt\": \"CORR\", \"lifecyle\": 1", StringComparison.Ordinal);

        var plainCompiled = Compile(plain);
        var noisyCompiled = Compile(noisy);

        Assert.Empty(plainCompiled.Diagnostics);
        Assert.NotEmpty(noisyCompiled.Diagnostics);
        Assert.Equal(plainCompiled.Hash, noisyCompiled.Hash, StringComparer.Ordinal);
        Assert.Equal(JsonSerializer.Serialize(plainCompiled.Plan), JsonSerializer.Serialize(noisyCompiled.Plan), StringComparer.Ordinal);
    }

    [Fact]
    public void Two_profiles_that_differ_in_what_runs_have_different_plans()
    {
        var first = Compile(Profile());
        var second = Compile(Profile(paths: Paths.Replace("\"maxGroupSize\": 6", "\"maxGroupSize\": 7", StringComparison.Ordinal)));

        Assert.NotEqual(JsonSerializer.Serialize(first.Plan), JsonSerializer.Serialize(second.Plan), StringComparer.Ordinal);
    }

    private sealed class TouchRule(string to) : INormalizationRule
    {
        public string RuleId => "custom.touch";

        public RulePhase Phase => RulePhase.Derive;

        public IReadOnlyList<FieldId> Reads => [];

        public IReadOnlyList<FieldId> Writes => [new FieldId(to)];

        public void Apply(ref RowContext row)
        {
        }
    }
}
