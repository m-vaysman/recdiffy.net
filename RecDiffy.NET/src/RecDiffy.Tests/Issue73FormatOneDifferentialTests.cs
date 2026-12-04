using System.Collections.Immutable;
using System.Globalization;
using RecDiffy.Results;
using RecDiffy.RulePacks.Trading;
using Xunit.Abstractions;
using static RecDiffy.Tests.SemanticsGroupAHarness;

#pragma warning disable CS0618 // The replaced attributions are the release these tests compare the registered ones with.

namespace RecDiffy.Tests;

// Issue 73, decision D15, as a guard rather than a list of cases. A generated grid of format version 1 net cash and pro rata
// entries runs through the registered attributions and through the attributions that ran before the read contract
// (DomainNetCashAttribution, and ProRataToQuantityAttribution, which did not change), registered in their place with no inputs
// declared, so that the engine's own gate has nothing to add. For every entry, every field of the result must be as favourable as
// before or less favourable (Exact, then WithinTolerance, then Break), and where a field's outcome is the same, so is its
// attribution. The cases that are less favourable must be of the kinds docs/RESULTS.md lists. Every profile declares its culture.
public class Issue73FormatOneDifferentialTests(ITestOutputHelper output)
{
    private static readonly RuleRegistry Current = TradingRulePack.AddTo(RuleRegistry.CreateCore());

    private static readonly RuleRegistry Released = Current with
    {
        Attributions = AttributionRegistry.Empty.Register(new DomainNetCashAttribution()).Register(new ProRataToQuantityAttribution()),
    };

    private static readonly string[] Columns = ["Id", "Ref", "Side", "Kind", "Qty", "Px", "Accrued", "Fee", "Net"];

    private static readonly CultureInfo[] Cultures = [CultureInfo.GetCultureInfo("en-US"), CultureInfo.GetCultureInfo("de-DE")];

    private const string Left = "L";

    private enum Role
    {
        Compared,
        Exempt,
        Identity,
        Undeclared,
    }

    // How a term is declared and compared, and how net cash names its attribution.
    private sealed record Shape(Role Quantity, Role Price, Role Accrued, Role Fees, bool Sibling)
    {
        public string Describe() => $"quantity {Quantity}, price {Price}, accrued {Accrued}, fees {Fees}, {(Sibling ? "sibling" : "inside")}";
    }

    private sealed record Case(string Key, Shape Shape, (decimal? Left, decimal? Right) Quantity, (decimal? Left, decimal? Right) Price, (decimal? Left, decimal? Right) Accrued, (decimal? Left, decimal? Right) Fees, (string Left, string Right) Asset, (string Left, string Right) Side, decimal Offset, CultureInfo Culture)
    {
        // Pro rata cases state the amount of the explained field, and no arithmetic derives it.
        public (decimal? Left, decimal? Right)? Amount { get; init; }

        public string Describe() => $"{Key} [{Culture.Name}] {Shape.Describe()}; qty {Quantity}, px {Price}, accrued {Accrued}, fees {Fees}, asset {Asset}, side {Side}, off {Offset.ToInvariant()}";
    }

    private sealed record Row(string Id, string Ref, string Side, string Kind, string Qty, string Px, string Accrued, string Fee, string Net);

    private static readonly SourceMap<Row> Map = new SourceMap<Row>()
        .Text("Id", row => row.Id).Text("Ref", row => row.Ref).Text("Side", row => row.Side).Text("Kind", row => row.Kind).Text("Qty", row => row.Qty)
        .Text("Px", row => row.Px).Text("Accrued", row => row.Accrued).Text("Fee", row => row.Fee).Text("Net", row => row.Net);

    private static string Text(decimal? amount, CultureInfo culture, string format = "0.00") => amount?.ToString(format, culture) ?? "";

    private static string DiffOf(Role role, string field, string tolerance) => role switch
    {
        Role.Compared => $"\"{field}\": {{ \"tolerance\": {{ \"absolute\": {tolerance} }} }}, ",
        Role.Exempt => $"\"{field}\": {{ \"applicableWhen\": {NeverHolds} }}, ",
        _ => "",
    };

    private static string FieldOf(Role role, string name, int scale) => role switch
    {
        Role.Undeclared => "",
        Role.Identity => Field(name, "Decimal", "Identity", scale),
        _ => Field(name, "Decimal", "Economic", scale),
    };

    private static string Profile(Shape shape, CultureInfo culture, bool proRata)
    {
        string[] terms = proRata ? ["Quantity"] : ["Quantity", "Price", "Accrued", "Fees"];
        Role RoleOf(string name) => name switch { "Quantity" => shape.Quantity, "Price" => shape.Price, "Accrued" => shape.Accrued, _ => shape.Fees };
        var fields = new[]
        {
            KeyField,
            "{ \"name\": \"Side\", \"type\": \"Symbol\", \"role\": \"Identity\" }",
            "{ \"name\": \"AssetClass\", \"type\": \"Symbol\", \"role\": \"Identity\" }",
            FieldOf(shape.Quantity, "Quantity", 0),
            proRata ? "" : FieldOf(shape.Price, "Price", 2),
            proRata ? "" : FieldOf(shape.Accrued, "Accrued", 2),
            proRata ? "" : FieldOf(shape.Fees, "Fees", 2),
            Field(proRata ? "Amount" : "NetCash", "Decimal", "Economic", 2),
        }.Where(field => field.Length > 0).ToArray();
        var parse = new[]
        {
            RoleOf("Quantity") is Role.Undeclared ? "" : Number("Qty", "Quantity"),
            proRata || shape.Price is Role.Undeclared ? "" : Number("Px", "Price"),
            proRata || shape.Accrued is Role.Undeclared ? "" : Number("Accrued", "Accrued"),
            proRata || shape.Fees is Role.Undeclared ? "" : Number("Fee", "Fees"),
            Number("Net", proRata ? "Amount" : "NetCash"),
        }.Where(rule => rule.Length > 0).ToArray();
        var attribution = proRata ? "trading.proRataToQuantity" : "trading.netCash";
        var target = proRata ? "Amount" : "NetCash";
        var attributed = shape.Sibling
            ? $"\"{target}\": {{ \"attributed\": \"{attribution}\", \"tolerance\": {{ \"absolute\": 1 }} }}"
            : $"\"{target}\": {{ \"tolerance\": {{ \"attributed\": \"{attribution}\" }} }}";
        var diff = string.Concat(terms.Select(term => DiffOf(RoleOf(term), term == "Fees" ? "Fees" : term, term == "Price" ? "0.05" : "1"))) + attributed;
        var text = Issue73ReadContractTests.Profile(1, Columns, fields, Side([KeyRule, Symbol("Side", "Side"), Symbol("Kind", "AssetClass")], parse), diff);
        return text.Replace("\"culture\": \"en-US\"", $"\"culture\": \"{culture.Name}\"", StringComparison.Ordinal);
    }

    private static decimal Zero(decimal? amount) => amount ?? 0m;

    private static (Row Left, Row Right) Rows(Case grid)
    {
        var culture = grid.Culture;
        var leftAsset = grid.Asset.Left.Length > 0 ? grid.Asset.Left : grid.Asset.Right;
        var leftSide = grid.Side.Left.Length > 0 ? grid.Side.Left : grid.Side.Right;
        var divisor = leftAsset is "Bond" ? 100m : 1m;
        decimal Principal(decimal? quantity, decimal? price) => decimal.Round(Zero(quantity) * Zero(price) / divisor, 2, MidpointRounding.ToEven);
        var sign = leftSide is "SELL" or "REC_FIXED" or "REC" ? -1m : 1m;
        var delta = Principal(grid.Quantity.Right, grid.Price.Right) - Principal(grid.Quantity.Left, grid.Price.Left)
            + Zero(grid.Accrued.Right) - Zero(grid.Accrued.Left) + (sign * (Zero(grid.Fees.Right) - Zero(grid.Fees.Left)));
        const decimal leftNet = 10_000m;
        var rightNet = leftNet + decimal.Round(delta, 2, MidpointRounding.ToEven) + grid.Offset;
        var (netLeft, netRight) = grid.Amount is { } amount ? (amount.Left, amount.Right) : (leftNet, (decimal?)rightNet);
        return (
            new Row("C" + grid.Key, "T" + grid.Key, grid.Side.Left, grid.Asset.Left, Text(grid.Quantity.Left, culture, "0"), Text(grid.Price.Left, culture), Text(grid.Accrued.Left, culture), Text(grid.Fees.Left, culture), Text(netLeft, culture)),
            new Row("C" + grid.Key, "T" + grid.Key, grid.Side.Right, grid.Asset.Right, Text(grid.Quantity.Right, culture, "0"), Text(grid.Price.Right, culture), Text(grid.Accrued.Right, culture), Text(grid.Fees.Right, culture), Text(netRight, culture)));
    }

    // One field's result, as far as the comparison goes.
    private sealed record Seen(FieldOutcome Outcome, string AttributedTo, decimal Delta);

    private static Dictionary<string, (FieldOutcome Outcome, Dictionary<string, Seen> Fields)> RunAll(RuleRegistry registry, Shape shape, CultureInfo culture, bool proRata, IReadOnlyList<Case> cases)
    {
        var rows = cases.Select(Rows).ToArray();
        var result = Reconciler.Run(
            Reconciler.Compile(ProfileDocument.Parse(Profile(shape, culture, proRata)), registry),
            RecordSources.FromObjects("left", rows.Select(pair => pair.Left), Map),
            RecordSources.FromObjects("right", rows.Select(pair => pair.Right), Map),
            ReferenceDataSet.Empty);
        return result.Entries.ToDictionary(
            entry => entry.Left.Single().RowKey,
            entry => (entry.Outcome, entry.Diffs.ToDictionary(diff => diff.Field.Name, diff => new Seen(diff.Outcome, string.Join("+", diff.AttributedTo), diff.Delta.Number), StringComparer.Ordinal)),
            StringComparer.Ordinal);
    }

    private static int Rank(FieldOutcome outcome) => outcome switch
    {
        FieldOutcome.Exact or FieldOutcome.NotCompared => 0,
        FieldOutcome.WithinTolerance => 1,
        FieldOutcome.Break => 2,
        _ => 3,
    };

    private static readonly Role[] Roles4 = [Role.Compared, Role.Exempt, Role.Identity, Role.Undeclared];

    private static readonly Role[] Roles3 = [Role.Compared, Role.Exempt, Role.Identity];

    // Every term is compared, exempt by applicableWhen, declared with role Identity, or not declared. The terms are the compared
    // quantity and price, and the accrued and the fees in each of the four.
    private static IEnumerable<Shape> NetCashShapes() =>
        from quantity in Roles3
        from price in Roles3
        from accrued in Roles4
        from fees in Roles4
        from sibling in new[] { false, true }
        select new Shape(quantity, price, accrued, fees, sibling);

    private static readonly (decimal? Left, decimal? Right)[] Quantities = [(100m, 100m), (100m, 101m), (100m, 150m)];

    private static readonly (decimal? Left, decimal? Right)[] Prices = [(10m, 10m), (10m, 10.01m), (10m, 10.50m)];

    private static readonly (decimal? Left, decimal? Right)[] Accruals = [(0m, 0m), (5m, 5m), (0m, 5m), (null, null), (null, 0m), (5m, null), (5m, 5.50m)];

    private static readonly (decimal? Left, decimal? Right)[] Fees = [(0m, 0m), (1m, 1m), (0m, 0.50m), (0m, 5m), (null, null), (null, 0m)];

    private static readonly (string Left, string Right)[] Assets = [("Equity", "Equity"), ("Bond", "Bond"), ("Equity", "Bond"), ("", ""), ("Equity", ""), ("Corporate", "Corporate"), ("FUT", "FUT")];

    private static readonly (string Left, string Right)[] Sides = [("BUY", "BUY"), ("SELL", "SELL"), ("BUY", "SELL"), ("", ""), ("BUY", ""), ("REC", "REC")];

    private static readonly decimal[] Offsets = [0m, 1m];

    private const int Perfect = 5003;

    // Every shape and culture takes the same number of cases from the whole product of the row values, spread across it by a
    // stride that shares no factor with its size, so each value of each dimension meets each shape.
    private static IEnumerable<Case> NetCashCases(Shape shape, CultureInfo culture, int shapeIndex, int perShape)
    {
        var radices = new[] { Quantities.Length, Prices.Length, Accruals.Length, Fees.Length, Assets.Length, Sides.Length, Offsets.Length };
        var total = radices.Aggregate(1, (product, radix) => product * radix);
        return Enumerable.Range(0, perShape).Select(step =>
        {
            var at = (int)(((long)shapeIndex * 7919 + ((long)step * Perfect)) % total);
            var digits = new int[radices.Length];
            for (var index = 0; index < radices.Length; index++)
            {
                digits[index] = at % radices[index];
                at /= radices[index];
            }

            return new Case($"{shapeIndex}x{step}", shape, Quantities[digits[0]], Prices[digits[1]], Accruals[digits[2]], Fees[digits[3]], Assets[digits[4]], Sides[digits[5]], Offsets[digits[6]], culture);
        });
    }

    private sealed record Finding(Case Case, string Field, FieldOutcome Before, FieldOutcome Now, string BeforeTo, string NowTo);

    private sealed record Report(int Cases, int Equal, int Less, int More, int AttributionDiffers, int OtherDiffers, string[] Offenders, Dictionary<string, int> Kinds, Finding[] LessFavourable);

    private static Report Compare(bool proRata, int perShape)
    {
        var shapes = (proRata ? ProRataShapes() : NetCashShapes()).ToArray();
        var offenders = new List<string>();
        var kinds = new Dictionary<string, int>(StringComparer.Ordinal);
        var less = new List<Finding>();
        int cases = 0, equal = 0, lessCount = 0, more = 0, attributionDiffers = 0, other = 0;
        foreach (var culture in Cultures)
        {
            foreach (var (shape, shapeIndex) in shapes.Select((shape, index) => (shape, index)))
            {
                var batch = (proRata ? ProRataCases(shape, culture, shapeIndex) : NetCashCases(shape, culture, shapeIndex, perShape)).ToArray();
                var before = RunAll(Released, shape, culture, proRata, batch);
                var now = RunAll(Current, shape, culture, proRata, batch);
                foreach (var grid in batch)
                {
                    cases++;
                    var key = "C" + grid.Key;
                    var (beforeOutcome, beforeFields) = before[key];
                    var (nowOutcome, nowFields) = now[key];
                    var names = beforeFields.Keys.Union(nowFields.Keys, StringComparer.Ordinal).ToArray();
                    var moved = false;
                    foreach (var name in names)
                    {
                        var was = beforeFields.GetValueOrDefault(name) ?? new Seen(FieldOutcome.Exact, "", 0m);
                        var is_ = nowFields.GetValueOrDefault(name) ?? new Seen(FieldOutcome.Exact, "", 0m);
                        if (Rank(is_.Outcome) > Rank(was.Outcome))
                        {
                            moved = true;
                            lessCount++;
                            less.Add(new Finding(grid, name, was.Outcome, is_.Outcome, was.AttributedTo, is_.AttributedTo));
                        }
                        else if (Rank(is_.Outcome) < Rank(was.Outcome))
                        {
                            more++;
                            offenders.Add($"MORE FAVOURABLE {grid.Describe()}: {name} {was.Outcome} to {is_.Outcome}");
                        }
                        else if (string.Equals(was.AttributedTo, is_.AttributedTo, StringComparison.Ordinal) is false)
                        {
                            attributionDiffers++;
                            offenders.Add($"ATTRIBUTION {grid.Describe()}: {name} {was.Outcome} [{was.AttributedTo}] to [{is_.AttributedTo}]");
                        }
                        else if (was.Delta != is_.Delta)
                        {
                            other++;
                            offenders.Add($"DELTA {grid.Describe()}: {name}");
                        }
                    }

                    if (Rank(nowOutcome) < Rank(beforeOutcome))
                    {
                        more++;
                        offenders.Add($"MORE FAVOURABLE ENTRY {grid.Describe()}: {beforeOutcome} to {nowOutcome}");
                    }
                    else if (Rank(nowOutcome) > Rank(beforeOutcome))
                    {
                        moved = true;
                    }

                    equal += moved ? 0 : 1;
                }
            }
        }

        foreach (var finding in less)
            foreach (var kind in Kinds(finding))
                kinds[kind] = kinds.GetValueOrDefault(kind) + 1;
        foreach (var finding in less.Where(finding => Kinds(finding).Length == 0))
            offenders.Add($"UNLISTED KIND {finding.Case.Describe()}: {finding.Field} {finding.Before} to {finding.Now}");
        return new Report(cases, equal, lessCount, more, attributionDiffers, other, [.. offenders], kinds, [.. less]);
    }

    // The kinds docs/RESULTS.md lists, each of which the grid must reach.
    private static readonly string[] ListedKinds =
    [
        "accrued exempt and differs",
        "fees exempt and differs",
        "asset class blank on both",
        "asset class differs",
        "side differs and the fee moves",
        "side differs and the fee does not move",
        "side blank on both and the fee moves",
    ];

    private static bool Differ(decimal? left, decimal? right) => Zero(left) != Zero(right);

    // The kinds docs/RESULTS.md lists under "Format version 1 results that changed", read from the case and not from the result.
    private static string[] Kinds(Finding finding)
    {
        var grid = finding.Case;
        var shape = grid.Shape;
        var feeMoves = Differ(grid.Fees.Left, grid.Fees.Right);
        var kinds = new List<string>();
        if (finding.Field is not "NetCash")
            return [];
        if (shape.Accrued is Role.Exempt && Differ(grid.Accrued.Left, grid.Accrued.Right))
            kinds.Add("accrued exempt and differs");
        if (shape.Fees is Role.Exempt && Differ(grid.Fees.Left, grid.Fees.Right))
            kinds.Add("fees exempt and differs");
        if (grid.Asset is ("", ""))
            kinds.Add("asset class blank on both");
        if (grid.Asset.Left != grid.Asset.Right && grid.Asset is not ("", ""))
            kinds.Add("asset class differs");
        if (grid.Side.Left != grid.Side.Right && grid.Side is not ("", "") && feeMoves)
            kinds.Add("side differs and the fee moves");
        if (grid.Side.Left != grid.Side.Right && grid.Side is not ("", "") && feeMoves is false)
            kinds.Add("side differs and the fee does not move");
        if (grid.Side is ("", "") && feeMoves)
            kinds.Add("side blank on both and the fee moves");
        return [.. kinds];
    }

    // Pro rata: the quantity is compared, exempt, or declared with role Identity. A root the profile does not declare is a compile error.
    private static IEnumerable<Shape> ProRataShapes() =>
        from quantity in Roles3
        from sibling in new[] { false, true }
        select new Shape(quantity, Role.Compared, Role.Compared, Role.Compared, sibling);

    private static readonly (decimal? Left, decimal? Right)[] ProRataQuantities = [(100m, 100m), (100m, 102m), (100m, 110m), (null, null), (100m, null), (null, 100m), (0m, 5m), (100m, 150m), (0m, 0m), (200m, 100m), (100m, 99m), (null, 0m)];

    private static readonly (decimal? Left, decimal? Right)[] Amounts = [(50m, 50m), (50m, 51m), (50m, 55m), (50m, 60m), (null, null), (null, 50m), (50m, null), (0m, 0m), (50m, 49m), (50m, 45m), (0m, 5m), (null, 0m)];

    private static IEnumerable<Case> ProRataCases(Shape shape, CultureInfo culture, int shapeIndex) =>
        from quantity in ProRataQuantities.Select((pair, index) => (pair, index))
        from amount in Amounts.Select((pair, index) => (pair, index))
        select new Case($"{shapeIndex}x{quantity.index}x{amount.index}", shape, quantity.pair, (null, null), (null, null), (null, null), ("Equity", "Equity"), ("BUY", "BUY"), 0m, culture) { Amount = amount.pair };

    [Fact]
    public void Net_cash_in_format_1_is_never_more_favourable_than_before_and_names_the_same_roots_where_the_outcome_is_the_same()
    {
        var report = Compare(proRata: false, perShape: 60);

        output.WriteLine($"net cash: {report.Cases} cases, {report.Equal} equal, {report.Less} less favourable fields, {report.More} more favourable, {report.AttributionDiffers} attribution differs, {report.OtherDiffers} other");
        output.WriteLine(string.Join("\n", report.Kinds.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"  {pair.Key}: {pair.Value}")));
        output.WriteLine(string.Join("\n", report.LessFavourable.Where(finding => finding.Field is "NetCash").GroupBy(finding => string.Join(" + ", Kinds(finding)), StringComparer.Ordinal)
            .SelectMany(group => group.Take(2).Select(finding => $"  e.g. [{group.Key}] {finding.Case.Describe()}: {finding.Before} [{finding.BeforeTo}] to {finding.Now} [{finding.NowTo}]"))));
        Assert.True(report.Cases >= 10_000, "The grid is thousands of cases.");
        Assert.All(ListedKinds, kind => Assert.True(report.Kinds.ContainsKey(kind), kind));
        Assert.True(report.Offenders.Length == 0, string.Join("\n", report.Offenders.Take(25)) + $"\n({report.Offenders.Length} in all)");
    }

    [Fact]
    public void Pro_rata_in_format_1_is_never_more_favourable_than_before_and_is_never_less_favourable_either()
    {
        var report = Compare(proRata: true, perShape: 0);

        output.WriteLine($"pro rata: {report.Cases} cases, {report.Equal} equal, {report.Less} less favourable fields, {report.More} more favourable, {report.AttributionDiffers} attribution differs, {report.OtherDiffers} other");
        Assert.True(report.Cases >= 1_000, "The grid is a thousand cases.");
        Assert.True(report.Offenders.Length == 0, string.Join("\n", report.Offenders.Take(25)) + $"\n({report.Offenders.Length} in all)");
    }
}
