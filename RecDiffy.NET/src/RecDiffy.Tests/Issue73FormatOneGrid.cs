using System.Globalization;
using RecDiffy.Results;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// Issue 73, decision D15: the generated grid behind Issue73FormatOneDifferentialTests. It builds format version 1 profiles of net cash
// and pro rata, the rows that run through them, and the comparison of two runs of the same grid, and it uses only the public engine,
// so the same source also runs against a packed release. A run is a function from a batch to what each entry's fields came to; the
// comparison takes two runs and says which fields are less favourable, which are more favourable, and which differ with the same
// outcome. Every profile declares its culture.
internal static class Issue73FormatOneGrid
{
    // How a term is declared and compared.
    public enum Role
    {
        Compared,
        Exempt,
        Identity,
        Undeclared,

        // Compared, and written by a rule whose condition is false on a row where the gate is not Y.
        Gated,

        // Fees only: compared, and written by fees.inferFromNet in the derive phase.
        Inferred,

        // Fees only: compared, and explained by trading.proRataToQuantity.
        ProRata,
    }

    // How the asset class or the side that selects the net cash formula is declared and written.
    public enum Selector
    {
        Written,
        Undeclared,

        // Declared, and written by a rule whose condition is false on a row where the gate is not Y.
        Gated,

        // Declared with type Text, and written by text.copy.
        Text,
    }

    // The order the fields are declared in.
    public enum Order
    {
        Declared,
        NetCashFirst,
        FeesAfterNetCash,
        Reversed,
    }

    // How a term is declared and compared, and how net cash names its attribution.
    public sealed record Shape(Role Quantity, Role Price, Role Accrued, Role Fees, bool Sibling, Selector Asset = Selector.Written, Selector Side = Selector.Written, Order Order = Order.Declared)
    {
        public string Describe() => $"quantity {Quantity}, price {Price}, accrued {Accrued}, fees {Fees}, {(Sibling ? "sibling" : "inside")}, asset {Asset}, side {Side}, order {Order}";
    }

    public sealed record Case(string Key, Shape Shape, (decimal? Left, decimal? Right) Quantity, (decimal? Left, decimal? Right) Price, (decimal? Left, decimal? Right) Accrued, (decimal? Left, decimal? Right) Fees, (string Left, string Right) Asset, (string Left, string Right) Side, decimal Offset, CultureInfo Culture, (string Left, string Right) Gate)
    {
        // Pro rata cases state the amount of the explained field, and no arithmetic derives it.
        public (decimal? Left, decimal? Right)? Amount { get; init; }

        public string Describe() => $"{Key} [{Culture.Name}] {Shape.Describe()}; qty {Quantity}, px {Price}, accrued {Accrued}, fees {Fees}, asset {Asset}, side {Side}, gate {Gate}, off {Offset.ToInvariant()}";
    }

    // The cases of one shape and one culture, which run through one profile.
    public sealed record Batch(int ShapeIndex, Shape Shape, CultureInfo Culture, bool ProRata, Case[] Cases)
    {
        public string Id => $"{(ProRata ? "PR" : "NC")}|{Culture.Name}|{ShapeIndex.ToInvariant()}";
    }

    // One field's result, as far as the comparison goes.
    public sealed record Seen(FieldOutcome Outcome, string AttributedTo, decimal Delta);

    // One entry's result: its outcome and its fields that are not Exact.
    public sealed record Entry(FieldOutcome Outcome, Dictionary<string, Seen> Fields);

    // What a run gave for each case of a batch, by the case's row key, or null when the profile was refused.
    public delegate Dictionary<string, Entry>? Run(Batch batch);

    public static readonly CultureInfo[] Cultures = [CultureInfo.GetCultureInfo("en-US"), CultureInfo.GetCultureInfo("de-DE")];

    // The absolute tolerance beside "attributed" where the profile gives the field one. A difference that is not past it is inside its own tolerance.
    public const decimal SiblingTolerance = 6m;

    private static readonly string[] Columns = ["Id", "Ref", "Side", "Kind", "Qty", "Px", "Accrued", "Fee", "Net", "Gate"];

    private sealed record Row(string Id, string Ref, string Side, string Kind, string Qty, string Px, string Accrued, string Fee, string Net, string Gate);

    private static readonly SourceMap<Row> Map = new SourceMap<Row>()
        .Text("Id", row => row.Id).Text("Ref", row => row.Ref).Text("Side", row => row.Side).Text("Kind", row => row.Kind).Text("Qty", row => row.Qty)
        .Text("Px", row => row.Px).Text("Accrued", row => row.Accrued).Text("Fee", row => row.Fee).Text("Net", row => row.Net).Text("Gate", row => row.Gate);

    private static string Text(decimal? amount, CultureInfo culture, string format = "0.00") => amount?.ToString(format, culture) ?? "";

    private const string GateHolds = "{ \"field\": \"Gate\", \"equals\": \"Y\" }";

    private static string Rule(string rule, string from, string to, bool gated) =>
        "{ \"rule\": \"" + rule + "\", \"from\": \"" + from + "\", \"to\": \"" + to + "\"" + (gated ? ", \"when\": " + GateHolds : "") + " }";

    private static string DiffOf(Role role, string field, string tolerance) => role switch
    {
        Role.Compared or Role.Gated or Role.Inferred => $"\"{field}\": {{ \"tolerance\": {{ \"absolute\": {tolerance} }} }}, ",
        Role.Exempt => $"\"{field}\": {{ \"applicableWhen\": {NeverHolds} }}, ",
        Role.ProRata => $"\"{field}\": {{ \"attributed\": \"trading.proRataToQuantity\" }}, ",
        _ => "",
    };

    private static string FieldOf(Role role, string name, int scale) => role switch
    {
        Role.Undeclared => "",
        Role.Identity => Field(name, "Decimal", "Identity", scale),
        _ => Field(name, "Decimal", "Economic", scale),
    };

    private static string TermRule(Role role, string column, string field) => role switch
    {
        Role.Undeclared or Role.Inferred => "",
        Role.Gated => Rule("decimal.parse", column, field, true),
        _ => Number(column, field),
    };

    private static string SelectorField(Selector selector, string name) => selector switch
    {
        Selector.Undeclared => "",
        Selector.Text => Field(name, "Text", "Identity"),
        _ => Field(name, "Symbol", "Identity"),
    };

    private static string SelectorRule(Selector selector, string column, string field) => selector switch
    {
        Selector.Undeclared => "",
        Selector.Text => Rule("text.copy", column, field, false),
        Selector.Gated => Rule("symbol.map", column, field, true),
        _ => Symbol(column, field),
    };

    private static string[] Present(IEnumerable<string> items) => [.. items.Where(item => item.Length > 0)];

    private static string[] InOrder(Order order, string[] fieldsAfterKey, IReadOnlyList<(string Name, string Json)> terms, (string Name, string Json) net) =>
        order switch
        {
            Order.NetCashFirst => [net.Json, .. fieldsAfterKey, .. terms.Select(term => term.Json)],
            Order.FeesAfterNetCash => [.. fieldsAfterKey, .. terms.Where(term => term.Name is not "Fees").Select(term => term.Json), net.Json, .. terms.Where(term => term.Name is "Fees").Select(term => term.Json)],
            Order.Reversed => [net.Json, .. terms.Reverse().Select(term => term.Json), .. fieldsAfterKey.Reverse()],
            _ => [.. fieldsAfterKey, .. terms.Select(term => term.Json), net.Json],
        };

    public static string Profile(Shape shape, CultureInfo culture, bool proRata)
    {
        string[] names = proRata ? ["Quantity"] : ["Quantity", "Price", "Accrued", "Fees"];
        Role RoleOf(string name) => name switch { "Quantity" => shape.Quantity, "Price" => shape.Price, "Accrued" => shape.Accrued, _ => shape.Fees };
        int ScaleOf(string name) => name switch { "Quantity" => 0, _ => 2 };
        var terms = names.Select(name => (Name: name, Json: FieldOf(RoleOf(name), name, ScaleOf(name)))).Where(term => term.Json.Length > 0).ToArray();
        var target = proRata ? "Amount" : "NetCash";
        var net = (Name: target, Json: Field(target, "Decimal", "Economic", 2));
        var selectors = Present([SelectorField(shape.Side, "Side"), SelectorField(shape.Asset, "AssetClass")]);
        var fields = (string[])[KeyField, .. InOrder(shape.Order, selectors, terms, net)];
        var identify = Present([KeyRule, SelectorRule(shape.Side, "Side", "Side"), SelectorRule(shape.Asset, "Kind", "AssetClass")]);
        var parse = Present(
        [
            TermRule(shape.Quantity, "Qty", "Quantity"),
            proRata ? "" : TermRule(shape.Price, "Px", "Price"),
            proRata ? "" : TermRule(shape.Accrued, "Accrued", "Accrued"),
            proRata ? "" : TermRule(shape.Fees, "Fee", "Fees"),
            Number("Net", target),
        ]);
        var derive = proRata || shape.Fees is not Role.Inferred ? [] : (string[])["{ \"rule\": \"fees.inferFromNet\", \"to\": \"Fees\" }"];
        var attribution = proRata ? "trading.proRataToQuantity" : "trading.netCash";
        var attributed = shape.Sibling
            ? $"\"{target}\": {{ \"attributed\": \"{attribution}\", \"tolerance\": {{ \"absolute\": {SiblingTolerance.ToInvariant()} }} }}"
            : $"\"{target}\": {{ \"tolerance\": {{ \"attributed\": \"{attribution}\" }} }}";
        var diff = string.Concat(names.Select(name => DiffOf(RoleOf(name), name, name is "Price" ? "0.05" : "1"))) + attributed;
        var side = "{ \"identify\": [ " + string.Join(", ", identify) + " ], \"parse\": [ " + string.Join(", ", parse) + " ], \"derive\": [ " + string.Join(", ", derive) + " ] }";
        return "{ \"formatVersion\": 1, \"profileId\": \"issue-73\", \"version\": \"1.0.0\", \"culture\": \"" + culture.Name + "\",\n"
            + "  \"sources\": { \"left\": { \"rowKey\": \"Id\", \"columns\": [ " + Listed(Columns) + " ] }, \"right\": { \"rowKey\": \"Id\", \"columns\": [ " + Listed(Columns) + " ] } },\n"
            + "  \"fields\": [ " + string.Join(", ", fields) + " ],\n"
            + "  \"normalization\": { \"left\": " + side + ", \"right\": " + side + " },\n"
            + "  \"paths\": [ { \"id\": \"all\", \"route\": { \"rule\": \"route.all\" }, \"passes\": [ { \"id\": \"P1\", \"pass\": \"match.naturalKey\", \"key\": [ \"TradeId\" ] } ], \"diff\": { \"fields\": { " + diff + " } } } ]\n}";
    }

    private static string Listed(string[] columns) => string.Join(", ", columns.Select(name => "\"" + name + "\""));

    private static decimal Zero(decimal? amount) => amount ?? 0m;

    private static string LeftOrRight((string Left, string Right) pair) => pair.Left.Length > 0 ? pair.Left : pair.Right;

    // The sign the fee takes in the net cash the rows state: the side of the left row, or of the right when the left is blank.
    private static decimal FeeSign(Case grid) => LeftOrRight(grid.Side) is "SELL" or "REC_FIXED" or "REC" ? -1m : 1m;

    private static (Row Left, Row Right) Rows(Case grid)
    {
        var culture = grid.Culture;
        var divisor = LeftOrRight(grid.Asset) is "Bond" ? 100m : 1m;
        decimal Principal(decimal? quantity, decimal? price) => decimal.Round(Zero(quantity) * Zero(price) / divisor, 2, MidpointRounding.ToEven);
        var delta = Principal(grid.Quantity.Right, grid.Price.Right) - Principal(grid.Quantity.Left, grid.Price.Left)
            + Zero(grid.Accrued.Right) - Zero(grid.Accrued.Left) + (FeeSign(grid) * (Zero(grid.Fees.Right) - Zero(grid.Fees.Left)));
        const decimal leftNet = 10_000m;
        var rightNet = leftNet + decimal.Round(delta, 2, MidpointRounding.ToEven) + grid.Offset;
        var (netLeft, netRight) = grid.Amount is { } amount ? (amount.Left, amount.Right) : (leftNet, (decimal?)rightNet);
        return (
            new Row("C" + grid.Key, "T" + grid.Key, grid.Side.Left, grid.Asset.Left, Text(grid.Quantity.Left, culture, "0"), Text(grid.Price.Left, culture), Text(grid.Accrued.Left, culture), Text(grid.Fees.Left, culture), Text(netLeft, culture), grid.Gate.Left),
            new Row("C" + grid.Key, "T" + grid.Key, grid.Side.Right, grid.Asset.Right, Text(grid.Quantity.Right, culture, "0"), Text(grid.Price.Right, culture), Text(grid.Accrued.Right, culture), Text(grid.Fees.Right, culture), Text(netRight, culture), grid.Gate.Right));
    }

    // Runs one batch through a registry. A profile the registry refuses gives null.
    public static Dictionary<string, Entry>? RunWith(RuleRegistry registry, Batch batch)
    {
        var rows = batch.Cases.Select(Rows).ToArray();
        CompiledProfile compiled;
        try
        {
            compiled = Reconciler.Compile(ProfileDocument.Parse(Profile(batch.Shape, batch.Culture, batch.ProRata)), registry);
        }
        catch (ProfileCompileException)
        {
            return null;
        }

        var result = Reconciler.Run(
            compiled,
            RecordSources.FromObjects("left", rows.Select(pair => pair.Left), Map),
            RecordSources.FromObjects("right", rows.Select(pair => pair.Right), Map),
            ReferenceDataSet.Empty);
        return result.Entries.ToDictionary(
            entry => entry.Left.Single().RowKey,
            entry => new Entry(entry.Outcome, entry.Diffs.ToDictionary(diff => diff.Field.Name, diff => new Seen(diff.Outcome, string.Join("+", diff.AttributedTo), diff.Delta.Number), StringComparer.Ordinal)),
            StringComparer.Ordinal);
    }

    public static int Rank(FieldOutcome outcome) => outcome switch
    {
        FieldOutcome.Exact or FieldOutcome.NotCompared => 0,
        FieldOutcome.WithinTolerance => 1,
        FieldOutcome.Break => 2,
        _ => 3,
    };

    private static readonly Role[] Roles3 = [Role.Compared, Role.Exempt, Role.Identity];

    private static readonly Role[] AccruedRoles = [Role.Compared, Role.Exempt, Role.Identity, Role.Undeclared, Role.Gated];

    private static readonly Role[] FeesRoles = [Role.Compared, Role.Exempt, Role.Identity, Role.Undeclared, Role.Gated, Role.Inferred, Role.ProRata];

    private static readonly Selector[] Selectors = [Selector.Written, Selector.Undeclared, Selector.Gated, Selector.Text];

    // The fee is inferred from the accrued and the quantity, so those are declared, and a fee explained pro rata follows a compared quantity.
    private static bool Valid(Shape shape) =>
        (shape.Fees is not Role.Inferred || (shape.Accrued is not Role.Undeclared && shape.Asset is not Selector.Undeclared && shape.Side is not Selector.Undeclared))
        && (shape.Fees is not Role.ProRata || shape.Quantity is Role.Compared);

    // The shapes of net cash, each with the number of cases it takes. Three families: every term role with the selectors written as before;
    // every selector declaration with quantity and price compared; and the orders the fields are declared in.
    public static IEnumerable<(Shape Shape, int Cases)> NetCashShapes()
    {
        var terms =
            from quantity in Roles3
            from price in Roles3
            from accrued in AccruedRoles
            from fees in FeesRoles
            from sibling in new[] { false, true }
            select new Shape(quantity, price, accrued, fees, sibling);
        var selectors =
            from asset in Selectors
            from side in Selectors
            where (asset, side) is not (Selector.Written, Selector.Written)
            from accrued in new[] { Role.Compared, Role.Exempt, Role.Gated }
            from fees in new[] { Role.Compared, Role.Exempt, Role.Gated, Role.Inferred, Role.ProRata }
            from sibling in new[] { false, true }
            select new Shape(Role.Compared, Role.Compared, accrued, fees, sibling, asset, side);
        var orders =
            from order in new[] { Order.NetCashFirst, Order.FeesAfterNetCash, Order.Reversed }
            from accrued in new[] { Role.Compared, Role.Exempt, Role.Gated }
            from fees in FeesRoles
            from sibling in new[] { false, true }
            select new Shape(Role.Compared, Role.Compared, accrued, fees, sibling, Order: order);
        return terms.Where(Valid).Select(shape => (Shape: shape, Cases: 60))
            .Concat(selectors.Where(Valid).Select(shape => (Shape: shape, Cases: 30)))
            .Concat(orders.Where(Valid).Select(shape => (Shape: shape, Cases: 40)));
    }

    // Pro rata: the quantity is compared, exempt, or declared with role Identity. A root the profile does not declare is a compile error.
    public static IEnumerable<Shape> ProRataShapes() =>
        from quantity in Roles3
        from sibling in new[] { false, true }
        select new Shape(quantity, Role.Compared, Role.Compared, Role.Compared, sibling);

    private static readonly (decimal? Left, decimal? Right)[] Quantities = [(100m, 100m), (100m, 101m), (100m, 150m)];

    private static readonly (decimal? Left, decimal? Right)[] Prices = [(10m, 10m), (10m, 10.01m), (10m, 10.50m)];

    private static readonly (decimal? Left, decimal? Right)[] Accruals = [(0m, 0m), (5m, 5m), (0m, 5m), (null, null), (null, 0m), (5m, null), (5m, 5.50m)];

    private static readonly (decimal? Left, decimal? Right)[] Fees = [(0m, 0m), (1m, 1m), (0m, 0.50m), (0m, 5m), (null, null), (null, 0m), (1m, 1.01m), (2m, 3m)];

    private static readonly (string Left, string Right)[] Assets = [("Equity", "Equity"), ("Bond", "Bond"), ("Equity", "Bond"), ("", ""), ("Equity", ""), ("Corporate", "Corporate"), ("FUT", "FUT"), ("Swap", "Swap")];

    private static readonly (string Left, string Right)[] Sides = [("BUY", "BUY"), ("SELL", "SELL"), ("BUY", "SELL"), ("", ""), ("BUY", ""), ("REC", "REC")];

    private static readonly decimal[] Offsets = [0m, 1m];

    // The gate of each row: both open, both shut, or one of each.
    private static readonly (string Left, string Right)[] Gates = [("Y", "Y"), ("N", "N"), ("Y", "N")];

    private const int Perfect = 5003;

    // Every shape and culture takes the same number of cases from the whole product of the row values, spread across it by a
    // stride that shares no factor with its size, so each value of each dimension meets each shape.
    private static IEnumerable<Case> NetCashCases(Shape shape, CultureInfo culture, int shapeIndex, int perShape)
    {
        var radices = new[] { Quantities.Length, Prices.Length, Accruals.Length, Fees.Length, Assets.Length, Sides.Length, Offsets.Length, Gates.Length };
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

            return new Case($"{shapeIndex}x{step}", shape, Quantities[digits[0]], Prices[digits[1]], Accruals[digits[2]], Fees[digits[3]], Assets[digits[4]], Sides[digits[5]], Offsets[digits[6]], culture, Gates[digits[7]]);
        });
    }

    private static readonly (decimal? Left, decimal? Right)[] ProRataQuantities = [(100m, 100m), (100m, 102m), (100m, 110m), (null, null), (100m, null), (null, 100m), (0m, 5m), (100m, 150m), (0m, 0m), (200m, 100m), (100m, 99m), (null, 0m)];

    private static readonly (decimal? Left, decimal? Right)[] Amounts = [(50m, 50m), (50m, 51m), (50m, 55m), (50m, 60m), (null, null), (null, 50m), (50m, null), (0m, 0m), (50m, 49m), (50m, 45m), (0m, 5m), (null, 0m)];

    private static IEnumerable<Case> ProRataCases(Shape shape, CultureInfo culture, int shapeIndex) =>
        from quantity in ProRataQuantities.Select((pair, index) => (pair, index))
        from amount in Amounts.Select((pair, index) => (pair, index))
        select new Case($"{shapeIndex}x{quantity.index}x{amount.index}", shape, quantity.pair, (null, null), (null, null), (null, null), ("Equity", "Equity"), ("BUY", "BUY"), 0m, culture, ("Y", "Y")) { Amount = amount.pair };

    // The batches of a grid, one for each shape and culture.
    public static IEnumerable<Batch> Batches(bool proRata, int perShape = 0)
    {
        var shapes = (proRata ? ProRataShapes().Select(shape => (Shape: shape, Cases: perShape)) : NetCashShapes()).ToArray();
        return from culture in Cultures
               from entry in shapes.Select((entry, index) => (entry.Shape, entry.Cases, Index: index))
               select new Batch(
                   entry.Index,
                   entry.Shape,
                   culture,
                   proRata,
                   [.. proRata ? ProRataCases(entry.Shape, culture, entry.Index) : NetCashCases(entry.Shape, culture, entry.Index, entry.Cases)]);
    }

    // The batches that declare the fields in another order, with the same batch declared in the usual order.
    public static IEnumerable<(Batch Reordered, Batch Declared)> OrderTwins() =>
        Batches(false).Where(batch => batch.Shape.Order is not Order.Declared)
            .Select(batch => (batch, batch with { Shape = batch.Shape with { Order = Order.Declared } }));

    // How many cases ran in two orders, and which of them came to a different result.
    public static (int Cases, string[] Differences) OrderDifferences(Run run)
    {
        var cases = 0;
        var differences = new List<string>();
        foreach (var (reordered, declared) in OrderTwins())
        {
            var other = run(reordered);
            var usual = run(declared);
            if (other is null || usual is null)
            {
                if (other is null != (usual is null))
                    differences.Add($"REFUSED IN ONE ORDER {reordered.Id} {reordered.Shape.Describe()}");
                continue;
            }

            foreach (var grid in reordered.Cases)
            {
                cases++;
                var key = "C" + grid.Key;
                var (outcome, fields) = other[key];
                var (usualOutcome, usualFields) = usual[key];
                var same = outcome == usualOutcome && fields.Count == usualFields.Count
                    && fields.All(pair => usualFields.TryGetValue(pair.Key, out var seen) && seen == pair.Value);
                if (same is false)
                    differences.Add($"ORDER {reordered.Shape.Order} {grid.Describe()}: {outcome} {string.Join(", ", fields.Select(pair => pair.Key + "=" + pair.Value.Outcome + "[" + pair.Value.AttributedTo + "]"))} against {usualOutcome} {string.Join(", ", usualFields.Select(pair => pair.Key + "=" + pair.Value.Outcome + "[" + pair.Value.AttributedTo + "]"))}");
            }
        }

        return (cases, [.. differences]);
    }

    public sealed record Finding(Case Case, string Field, FieldOutcome Before, FieldOutcome Now, string BeforeTo, string NowTo, decimal Delta);

    public sealed record Report(int Cases, int Refused, int Equal, int Less, int More, int AttributionDiffers, int OtherDiffers, string[] Offenders, Dictionary<string, int> Kinds, Dictionary<string, int> Alone, Finding[] LessFavourable);

    // Compares two runs of the grid, the release before the read contract and the registered attributions.
    public static Report Compare(bool proRata, int perShape, Run before, Run now)
    {
        var offenders = new List<string>();
        var less = new List<Finding>();
        int cases = 0, refused = 0, equal = 0, lessCount = 0, more = 0, attributionDiffers = 0, other = 0;
        foreach (var batch in Batches(proRata, perShape))
        {
            var was = before(batch);
            var is_ = now(batch);
            if (was is null || is_ is null)
            {
                refused++;
                if (was is null != (is_ is null))
                    offenders.Add($"REFUSED ON ONE SIDE {batch.Id} {batch.Shape.Describe()}: before {was is null}, now {is_ is null}");
                continue;
            }

            foreach (var grid in batch.Cases)
            {
                cases++;
                var key = "C" + grid.Key;
                var (beforeOutcome, beforeFields) = was[key];
                var (nowOutcome, nowFields) = is_[key];
                var moved = false;
                foreach (var name in beforeFields.Keys.Union(nowFields.Keys, StringComparer.Ordinal))
                {
                    var wasSeen = beforeFields.GetValueOrDefault(name) ?? new Seen(FieldOutcome.Exact, "", 0m);
                    var nowSeen = nowFields.GetValueOrDefault(name) ?? new Seen(FieldOutcome.Exact, "", 0m);
                    if (Rank(nowSeen.Outcome) > Rank(wasSeen.Outcome))
                    {
                        moved = true;
                        lessCount++;
                        less.Add(new Finding(grid, name, wasSeen.Outcome, nowSeen.Outcome, wasSeen.AttributedTo, nowSeen.AttributedTo, nowSeen.Delta));
                    }
                    else if (Rank(nowSeen.Outcome) < Rank(wasSeen.Outcome))
                    {
                        more++;
                        offenders.Add($"MORE FAVOURABLE {grid.Describe()}: {name} {wasSeen.Outcome} to {nowSeen.Outcome}");
                    }
                    else if (string.Equals(wasSeen.AttributedTo, nowSeen.AttributedTo, StringComparison.Ordinal) is false)
                    {
                        attributionDiffers++;
                        offenders.Add($"ATTRIBUTION {grid.Describe()}: {name} {wasSeen.Outcome} [{wasSeen.AttributedTo}] to [{nowSeen.AttributedTo}]");
                    }
                    else if (wasSeen.Delta != nowSeen.Delta)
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

        var kinds = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var finding in less)
            foreach (var kind in Kinds(finding))
                kinds[kind] = kinds.GetValueOrDefault(kind) + 1;
        var alone = less.Select(Kinds).Where(found => found.Length == 1).GroupBy(found => found[0], StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        foreach (var finding in less.Where(finding => Kinds(finding).Length == 0))
            offenders.Add($"UNLISTED KIND {finding.Case.Describe()}: {finding.Field} {finding.Before} to {finding.Now}");
        foreach (var finding in less.Where(InsideItsOwnTolerance))
            offenders.Add($"LESS FAVOURABLE INSIDE ITS OWN TOLERANCE {finding.Case.Describe()}: {finding.Field} {finding.Before} to {finding.Now}, delta {finding.Delta.ToInvariant()}");
        return new Report(cases, refused, equal, lessCount, more, attributionDiffers, other, [.. offenders], kinds, alone, [.. less]);
    }

    // The kinds docs/RESULTS.md lists, each of which the grid must reach.
    public static readonly string[] ListedKinds =
    [
        "accrued exempt and differs",
        "fees exempt and differs",
        "asset class blank on both",
        "asset class differs",
        "side differs and the fee moves",
        "side differs and the fee does not move",
        "side blank on both and the fee moves",
        "asset class not declared",
        "asset class declared but not written on the row",
        "side declared but not written on the row",
        "side not declared and the fee moves",
        "accrued compared but not written on the row",
        "fees compared but not written on the row",
        "street fee cannot be inferred",
    ];

    private static bool Differ(decimal? left, decimal? right) => Zero(left) != Zero(right);

    // A field measured inside the numeric tolerance the profile gives it keeps the outcome the release gave, so it is never a less favourable result.
    private static bool InsideItsOwnTolerance(Finding finding) =>
        finding.Case.Shape.Sibling && Math.Abs(finding.Delta) <= SiblingTolerance;

    // What a selector holds on each row: null when no rule wrote it, which is every row of an undeclared one and a row the gate shuts out of a gated one.
    private static (string? Left, string? Right) Held(Selector selector, (string Left, string Right) value, (string Left, string Right) gate) => selector switch
    {
        Selector.Undeclared => (null, null),
        Selector.Gated => (gate.Left is "Y" ? value.Left : null, gate.Right is "Y" ? value.Right : null),
        _ => (value.Left, value.Right),
    };

    // The fee the profile compares as the rows state it, or as fees.inferFromNet gives it: whether it moves between the sides.
    private static bool FeeMoves(Case grid) =>
        grid.Shape.Fees is Role.Inferred
            ? (FeeSign(grid) * (Zero(grid.Fees.Right) - Zero(grid.Fees.Left))) + grid.Offset != 0m
            : Differ(grid.Fees.Left, grid.Fees.Right);

    private static readonly string[] KnownSides = ["BUY", "SELL", "PAY_FIXED", "REC_FIXED"];

    // fees.inferFromNet gives no fee for a side it does not know, an asset class with no principal, or an accrued it cannot take as zero.
    private static bool CannotInfer(Case grid, (string? Left, string? Right) asset, (string? Left, string? Right) side, bool leftWritten, bool rightWritten) =>
        new[] { (asset.Left, side.Left, leftWritten ? grid.Accrued.Left : null), (asset.Right, side.Right, rightWritten ? grid.Accrued.Right : null) }
            .Any(row => row.Item1 is not ("Bond" or "Equity" or "Forward") || KnownSides.Contains(row.Item2, StringComparer.Ordinal) is false
                || (row.Item3 is null && row.Item1 is not ("Equity" or "Forward")));

    // The kinds docs/RESULTS.md lists under "Format version 1 results that changed", read from the case and not from the result.
    public static string[] Kinds(Finding finding)
    {
        var grid = finding.Case;
        var shape = grid.Shape;
        if (finding.Field is not "NetCash")
            return [];
        var asset = Held(shape.Asset, grid.Asset, grid.Gate);
        var side = Held(shape.Side, grid.Side, grid.Gate);
        var feeMoves = FeeMoves(grid);
        var shut = grid.Gate is not ("Y", "Y");
        var kinds = new List<string>();
        if (shape.Accrued is Role.Exempt && Differ(grid.Accrued.Left, grid.Accrued.Right))
            kinds.Add("accrued exempt and differs");
        if (shape.Fees is Role.Exempt && Differ(grid.Fees.Left, grid.Fees.Right))
            kinds.Add("fees exempt and differs");
        if (shape.Accrued is Role.Gated && shut)
            kinds.Add("accrued compared but not written on the row");
        if (shape.Fees is Role.Gated && shut)
            kinds.Add("fees compared but not written on the row");
        if (shape.Fees is Role.Inferred && CannotInfer(grid, asset, side, shape.Accrued is not Role.Gated || grid.Gate.Left is "Y", shape.Accrued is not Role.Gated || grid.Gate.Right is "Y"))
            kinds.Add("street fee cannot be inferred");
        if (shape.Asset is Selector.Undeclared)
            kinds.Add("asset class not declared");
        else if (asset.Left is null || asset.Right is null)
            kinds.Add("asset class declared but not written on the row");
        else if (asset is ("", ""))
            kinds.Add("asset class blank on both");
        else if (asset.Left != asset.Right)
            kinds.Add("asset class differs");
        if (shape.Side is Selector.Undeclared)
        {
            if (feeMoves)
                kinds.Add("side not declared and the fee moves");
        }
        else if (side.Left is null || side.Right is null)
        {
            kinds.Add("side declared but not written on the row");
        }
        else if (side.Left != side.Right && side is not ("", ""))
        {
            kinds.Add(feeMoves ? "side differs and the fee moves" : "side differs and the fee does not move");
        }
        else if (side is ("", "") && feeMoves)
        {
            kinds.Add("side blank on both and the fee moves");
        }

        return [.. kinds];
    }
}
