using System.Collections.Immutable;
using RecDiffy.Results;
using RecDiffy.RulePacks.Trading;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// Issue 73, an illegal state fails early. A compiled profile of format version 2 gives every rule that has a condition a typed
// condition, and every byField route a typed route. A profile that lacks one is a defect in the compiler, and the run throws
// InvalidOperationException. It does not read the rule as having no condition, or the route as the text route of format version 1.
// Format version 1 has neither typed object and keeps running as it always did.
public class Issue73MissingTypedReadTests
{
    private static readonly string[] Columns = ["Id", "Ref", "Kind", "Desk", "Qty", "Amt"];

    private const string Header = "Id,Ref,Kind,Desk,Qty,Amt";

    private static readonly string[] Fields =
    [
        KeyField,
        "{ \"name\": \"AssetClass\", \"type\": \"Symbol\", \"role\": \"Identity\" }",
        Field("Quantity", "Decimal", "Economic", 2),
        Field("Amount", "Decimal", "Economic", 2),
    ];

    private static readonly string Path = "{ \"id\": \"bond\", \"route\": { \"rule\": \"route.byField\", \"field\": \"AssetClass\", \"equals\": \"Bond\" }, \"passes\": [ { \"id\": \"P1\", \"pass\": \"match.naturalKey\", \"key\": [ \"TradeId\" ] } ], \"diff\": { \"fields\": { } } }";

    // Quantity is parsed only for desk A. The route is on AssetClass.
    private static string Side() => Issue73ReadContractTests.SideText(
        [KeyRule, Symbol("Kind", "AssetClass")],
        [Issue73ReadContractTests.Call("decimal.parse", "\"from\": \"Qty\", \"to\": \"Quantity\"", Issue73ReadContractTests.Equal("Desk", "A")), Number("Amt", "Amount")],
        [],
        []);

    private static CompiledProfile Compiled(int version) =>
        Reconciler.Compile(
            ProfileDocument.Parse(Issue73ReadContractTests.Profile(version, Columns, Columns, Fields, Side(), Side(), Path)),
            TradingRulePack.AddTo(RuleRegistry.CreateCore()));

    private static IReconciliationResult Run(CompiledProfile profile) =>
        Reconciler.Run(profile, Source("left", "L1"), Source("right", "R1"), ReferenceDataSet.Empty);

    private static RecordSource Source(string name, string id)
    {
        var map = Columns.Select((column, index) => (column, index))
            .Aggregate(new SourceMap<string[]>(), (acc, pair) => acc.Text(pair.column, row => row[pair.index]));
        return RecordSources.FromObjects(name, new[] { new[] { id, "T1", "Bond", "A", "5", "10.00" } }, map);
    }

    private static CompiledProfile Rebuilt(CompiledProfile profile, IReadOnlyList<CompiledRule>? left = null, ReadContract? reads = null) =>
        new(profile.ProfileId, profile.Version, profile.FormatVersion, profile.Hash, profile.Document, left ?? profile.LeftRules, profile.RightRules)
        {
            Reading = profile.Reading,
            Attributions = profile.Attributions,
            Reads = reads ?? profile.Reads,
        };

    private static IReadOnlyList<CompiledRule> WithoutTypedConditions(IReadOnlyList<CompiledRule> rules) =>
        [.. rules.Select(rule => rule with { Typed = null })];

    [Fact]
    public void The_compiled_profile_of_format_version_2_holds_a_typed_condition_for_every_rule_that_has_one()
    {
        var profile = Compiled(2);

        Assert.Contains(profile.LeftRules, rule => rule.When is not null);
        Assert.All(profile.LeftRules.Concat(profile.RightRules).Where(rule => rule.When is not null), rule => Assert.NotNull(rule.Typed));
        Assert.NotNull(Assert.Single(profile.Reads!.Paths).RouteTyped);
        Assert.Equal(Alignment.Matched, Assert.Single(Run(profile).Entries).Alignment);
    }

    [Fact]
    public void A_rule_with_a_condition_and_no_typed_condition_in_format_version_2_fails_the_run()
    {
        var profile = Compiled(2);
        var broken = Rebuilt(profile, left: WithoutTypedConditions(profile.LeftRules));

        var error = Assert.Throws<InvalidOperationException>(() => Run(broken));

        Assert.Contains("typed condition", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_by_field_route_with_no_typed_route_in_format_version_2_fails_the_run()
    {
        var profile = Compiled(2);
        var paths = profile.Reads!.Paths.Select(path => path with { RouteTyped = null }).ToImmutableArray();
        var broken = Rebuilt(profile, reads: profile.Reads with { Paths = paths });

        var error = Assert.Throws<InvalidOperationException>(() => Run(broken));

        Assert.Contains("typed route", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_rule_that_has_no_condition_needs_no_typed_condition()
    {
        var profile = Compiled(2);
        var rules = profile.LeftRules.Select(rule => rule.When is null ? rule with { Typed = null } : rule).ToArray();

        Assert.Equal(Alignment.Matched, Assert.Single(Run(Rebuilt(profile, left: rules)).Entries).Alignment);
    }

    [Fact]
    public void A_route_that_takes_every_row_needs_no_typed_route()
    {
        var json = Issue73ReadContractTests.Profile(2, Columns, Fields, Side());

        var profile = Reconciler.Compile(ProfileDocument.Parse(json), TradingRulePack.AddTo(RuleRegistry.CreateCore()));

        Assert.Null(Assert.Single(profile.Reads!.Paths).RouteTyped);
        Assert.Equal(Alignment.Matched, Assert.Single(Run(profile).Entries).Alignment);
    }

    [Fact]
    public void Format_version_1_holds_no_typed_objects_and_runs_on_the_text_condition_and_the_text_route()
    {
        var profile = Compiled(1);

        Assert.Null(profile.Reads);
        Assert.All(profile.LeftRules, rule => Assert.Null(rule.Typed));
        Assert.Equal(Alignment.Matched, Assert.Single(Run(profile).Entries).Alignment);
    }

    [Fact]
    public void Compiling_a_format_version_2_profile_with_no_read_contract_fails_instead_of_dropping_the_conditions()
    {
        var profile = Compiled(2);

        var error = Assert.Throws<InvalidOperationException>(() => ProfileCompiler.Conditioned(profile.LeftRules, null, 2));

        Assert.Contains("typed condition", error.Message, StringComparison.Ordinal);
        Assert.Same(profile.LeftRules, ProfileCompiler.Conditioned(profile.LeftRules, null, 1));
    }

    [Fact]
    public void Compiling_a_format_version_2_profile_whose_contract_has_another_rule_count_fails_too()
    {
        var profile = Compiled(2);
        var shorter = profile.Reads!.Left.RemoveAt(0);

        Assert.Throws<InvalidOperationException>(() => ProfileCompiler.Conditioned(profile.LeftRules, shorter, 2));
    }
}
