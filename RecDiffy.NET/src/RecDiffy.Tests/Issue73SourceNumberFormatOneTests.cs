using System.Collections.Immutable;
using System.Globalization;
using RecDiffy.Rules;
using RecDiffy.RulePacks.Trading;

#pragma warning disable CS0618 // The replaced rules are the base these tests compare the registered rules with.

namespace RecDiffy.Tests;

// Issue 73, source numbers, format version 1. A profile that is not of format version 2 reads, rounds and falls back exactly as it
// did: decimal.parse, decimal.scale, quantity.absolute and price.from32nds are now built from one shared step, and each is
// compared here, cell by cell, with the rule it replaced. The comparison covers the cell written, why a cell is empty, the
// diagnostics and the trace. decimal.parse in format version 2 is compared with the wrapper that refused a digit beyond the scale.
public class Issue73SourceNumberFormatOneTests
{
    private static readonly object?[] Numbers =
    [
        "33.333", "-33.333", "33.33", "33.330", "100.000", "0.005", "-0.005", "0.1", "12345", "1,234.5", "1.234,5", "33,333", " 42 ", "-0",
        "abc", "N/A", "", "  ", null, 7, 7L, 12.5m, 1.5d, 1.5f, "99999999999999999999.99", "0.0000000000000000000000000001",
    ];

    private static readonly object?[] Prices = ["99-01", "99-01+", "100-00", "0-00", "99-31+", "99-32", "9-1", "abc", "", null, "  99-01  ", 99.5m];

    private static readonly MidpointMode[] Midpoints = [MidpointMode.ToEven, MidpointMode.AwayFromZero];

    private static readonly CultureInfo[] Cultures = [CultureInfo.InvariantCulture, CultureInfo.GetCultureInfo("de-DE")];

    private static ImmutableDictionary<string, string> Strings(params (string Name, string Value)[] pairs) =>
        pairs.ToImmutableDictionary(pair => pair.Name, pair => pair.Value, StringComparer.Ordinal);

    private static INormalizationRule Registered(string ruleId, ImmutableDictionary<string, string> strings, int scale, MidpointMode midpoint, CultureInfo culture, bool refuseBeyondScale)
    {
        var registry = TradingRulePack.AddTo(RuleRegistry.CreateCore());
        Assert.True(registry.TryGet(ruleId, out var registration));
        var call = new RuleCall(ruleId, null, strings, ImmutableDictionary<string, IReadOnlyList<string>>.Empty, ImmutableDictionary<string, IReadOnlyDictionary<string, string>>.Empty);
        var schema = new FieldSchema([new FieldDeclaration("Quantity", FieldType.Decimal, FieldRole.Economic, scale)]);
        return registration.CreateWithSettings(call, schema, new RuleSettings(midpoint, culture, true) { RefuseBeyondScale = refuseBeyondScale });
    }

    private static string Describe(RowContext row) =>
        string.Join("; ", row.Values.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair =>
            pair.Key + "=" + pair.Value.Type + "/" + pair.Value.IsNull + "/" + pair.Value.Number.ToInvariant() + "/" + pair.Value.Text + "/" + row.EmptyReasonOf(pair.Key)))
        + " | " + string.Join("; ", row.Diagnostics.Select(diagnostic => diagnostic.Code + "/" + diagnostic.Severity + "/" + diagnostic.RuleId + "/" + diagnostic.Field + "/" + diagnostic.RawText))
        + " | " + string.Join("; ", row.Traces.Select(trace => trace.RuleId + "/" + trace.Field + "/" + trace.Raw + "/" + trace.Canonical));

    private static RowContext Run(INormalizationRule rule, object? raw, Func<RowContext, RowContext>? seed)
    {
        var row = RowContext.Create("L1", Side.Left, new Dictionary<string, object?>(StringComparer.Ordinal) { ["Qty"] = raw });
        var seeded = seed is null ? row : seed(row);
        rule.Apply(ref seeded);
        return seeded;
    }

    private static string[] Differences(Func<INormalizationRule> replaced, Func<INormalizationRule> current, IEnumerable<object?> cells, Func<RowContext, RowContext>? seed = null) =>
        [.. cells
            .Select(raw => (Raw: raw, Replaced: Describe(Run(replaced(), raw, seed)), Current: Describe(Run(current(), raw, seed))))
            .Where(pair => string.Equals(pair.Replaced, pair.Current, StringComparison.Ordinal) is false)
            .Select(pair => "[" + pair.Raw + "] replaced: " + pair.Replaced + " current: " + pair.Current)];

    private static Func<RowContext, RowContext> HoldsNumber(decimal number) =>
        row => row.Write("Qty", CanonicalCell.FromDecimal(number), "seed", null, null);

    private static Func<RowContext, RowContext> HoldsText(string text) =>
        row => row.Write("Qty", CanonicalCell.FromText(text), "seed", null, null);

    private static Func<RowContext, RowContext> HoldsNothing() =>
        row => row.Write("Qty", CanonicalCell.Null(FieldType.Decimal, EmptyReason.Unreadable), "seed", "N/A", null);

    [Fact]
    public void Decimal_parse_in_format_1_equals_the_rule_it_replaced()
    {
        var strings = Strings(("from", "Qty"), ("to", "Quantity"));
        var differences = (from scale in new[] { 0, 2, 6 }
                           from midpoint in Midpoints
                           from culture in Cultures
                           select Differences(
                               () => new CultureDecimalRule("Qty", "Quantity", scale, midpoint, culture.NumberFormat),
                               () => Registered("decimal.parse", strings, scale, midpoint, culture, refuseBeyondScale: false),
                               Numbers)).SelectMany(found => found).ToArray();

        Assert.Empty(differences);
    }

    [Fact]
    public void Decimal_parse_in_format_2_equals_the_wrapper_that_refused_a_digit_beyond_the_scale()
    {
        var strings = Strings(("from", "Qty"), ("to", "Quantity"));
        var differences = (from scale in new[] { 0, 2, 6 }
                           from midpoint in Midpoints
                           from culture in Cultures
                           select Differences(
                               () => new ExactScaleDecimalRule("Qty", "Quantity", scale, midpoint, culture.NumberFormat),
                               () => Registered("decimal.parse", strings, scale, midpoint, culture, refuseBeyondScale: true),
                               Numbers)).SelectMany(found => found).ToArray();

        Assert.Empty(differences);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("1000")]
    [InlineData("0.001")]
    [InlineData("-2.5")]
    [InlineData("0.0000000000000000000000000001")]
    [InlineData("79228162514264337593543950335")]
    public void Decimal_scale_in_format_1_equals_the_rule_it_replaced(string factor)
    {
        var strings = Strings(("from", "Qty"), ("to", "Quantity"), ("factor", factor));
        var differences = (from scale in new[] { 0, 2, 6 }
                           from midpoint in Midpoints
                           from culture in Cultures
                           select Differences(
                               () => FactorDecimalRule.Create(
                                   new RuleCall("decimal.scale", null, strings, ImmutableDictionary<string, IReadOnlyList<string>>.Empty, ImmutableDictionary<string, IReadOnlyDictionary<string, string>>.Empty),
                                   new FieldSchema([new FieldDeclaration("Quantity", FieldType.Decimal, FieldRole.Economic, scale)]),
                                   new RuleSettings(midpoint, culture, true)),
                               () => Registered("decimal.scale", strings, scale, midpoint, culture, refuseBeyondScale: false),
                               Numbers)).SelectMany(found => found).ToArray();

        Assert.Empty(differences);
    }

    [Fact]
    public void Quantity_absolute_in_format_1_equals_the_rule_it_replaced_with_and_without_a_field_of_the_same_name()
    {
        var strings = Strings(("from", "Qty"), ("to", "Quantity"));
        Func<RowContext, RowContext>?[] seeds = [null, HoldsNumber(-5.125m), HoldsNumber(0m), HoldsNothing(), HoldsText("x")];
        var differences = (from scale in new[] { 0, 2, 6 }
                           from midpoint in Midpoints
                           from culture in Cultures
                           from seed in seeds
                           select Differences(
                               () => new ScaledQuantityRule("Qty", "Quantity", culture.NumberFormat, scale, midpoint),
                               () => Registered("quantity.absolute", strings, scale, midpoint, culture, refuseBeyondScale: false),
                               Numbers,
                               seed)).SelectMany(found => found).ToArray();

        Assert.Empty(differences);
    }

    [Fact]
    public void Price_from_32nds_in_format_1_equals_the_rule_it_replaced_with_and_without_a_field_of_the_same_name()
    {
        var strings = Strings(("from", "Qty"), ("to", "Quantity"));
        Func<RowContext, RowContext>?[] seeds = [null, HoldsText("100-16"), HoldsText("junk"), HoldsNumber(100.5m), HoldsNothing()];
        var differences = (from scale in new[] { 0, 4, 5, 6 }
                           from midpoint in Midpoints
                           from seed in seeds
                           select Differences(
                               () => new BlankAware32ndsRule("Qty", "Quantity", scale, midpoint),
                               () => Registered("price.from32nds", strings, scale, midpoint, CultureInfo.InvariantCulture, refuseBeyondScale: false),
                               Prices,
                               seed)).SelectMany(found => found).ToArray();

        Assert.Empty(differences);
    }

    // The registry builds one rule for each name whatever the format version, and nothing builds a rule it replaced.
    [Theory]
    [InlineData("decimal.parse", false)]
    [InlineData("decimal.parse", true)]
    [InlineData("decimal.scale", false)]
    [InlineData("decimal.scale", true)]
    [InlineData("quantity.absolute", false)]
    [InlineData("quantity.absolute", true)]
    [InlineData("price.from32nds", false)]
    [InlineData("price.from32nds", true)]
    public void Each_registration_builds_the_new_rule_in_both_format_versions_and_never_a_replaced_rule(string ruleId, bool formatTwo)
    {
        var strings = Strings(("from", "Qty"), ("to", "Quantity"), ("factor", "1000"));

        var rule = Registered(ruleId, strings, 2, MidpointMode.ToEven, CultureInfo.InvariantCulture, refuseBeyondScale: formatTwo);

        Assert.Equal(ruleId, rule.RuleId);
        Assert.Null(rule.GetType().GetCustomAttributes(typeof(ObsoleteAttribute), inherit: false).FirstOrDefault());
        Assert.IsType(
            ruleId switch
            {
                "decimal.parse" or "decimal.scale" => typeof(SourceDecimalRule),
                "quantity.absolute" => typeof(SourceAbsoluteQuantityRule),
                _ => typeof(SourceFrom32ndsRule),
            },
            rule);
    }

    [Fact]
    public void The_shared_step_rounds_in_format_1_and_refuses_only_a_digit_that_would_be_lost_in_format_2()
    {
        var rounding = new SourceNumberTarget("decimal.parse", "Quantity", 2, MidpointMode.ToEven, refuseBeyondScale: false);
        var refusing = new SourceNumberTarget("decimal.parse", "Quantity", 2, MidpointMode.ToEven, refuseBeyondScale: true);

        Assert.Equal(33.33m, rounding.Fit(33.333m));
        Assert.Equal(33.34m, rounding.Fit(33.335m));
        Assert.Null(refusing.Fit(33.333m));
        Assert.Null(refusing.Fit(33.335m));
        Assert.Equal(33.33m, refusing.Fit(33.330m));
        Assert.Equal(100m, refusing.Fit(100.000m));
        Assert.Equal(0m, refusing.Fit(0.000m));
        Assert.Equal(-33.33m, refusing.Fit(-33.3300m));
        Assert.Null(refusing.Fit(-33.333m));
    }
}
