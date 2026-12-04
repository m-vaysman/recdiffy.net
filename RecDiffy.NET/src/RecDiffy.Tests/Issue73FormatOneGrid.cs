using System.Globalization;
using RecDiffy.Results;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// Issue 73, decisions D15 and D18: the generated grid behind Issue73FormatOneDifferentialTests. It builds format version 1 profiles of
// net cash and pro rata, the rows that run through them, and the comparison of two runs of the same grid, and it uses only the public
// engine, so the same source also runs against a packed release. A run is a function from a batch to what each entry's fields came to;
// the comparison takes two runs and says which fields are less favourable, which are more favourable, and which differ with the same
// outcome. The rule that says which net cash results may be less favourable is Issue73FormatOneRule, computed from the case alone.
// Every profile declares its culture.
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

        // Exempt, and written by a rule whose condition is false on a row where the gate is not Y.
        ExemptGated,

        // Declared with type Text, compared, and written by text.copy.
        Text,

        // Compared, and written by a rule that reads a column the source does not have.
        AbsentColumn,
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

        // Declared, and written by a rule that reads a column the source does not have.
        AbsentColumn,

        // Declared, and written by two rules with exclusive conditions: the gate is Y, or the gate is N. A gate of Z reaches neither.
        TwoWriters,
    }

    // The order the fields are declared in.
    public enum Order
    {
        Declared,
        NetCashFirst,
        FeesAfterNetCash,
        Reversed,
    }

    // The numeric tolerance written beside "attributed": an absolute bound, a relative bound, or both, and whether a condition on the Gate column limits it.
    public sealed record Own(decimal? Absolute, decimal? Relative, bool Conditional)
    {
        // The tolerance the grid has always given a sibling shape: an absolute bound that has no condition.
        public static readonly Own Plain = new(SiblingTolerance, null, false);

        public static readonly Own ConditionalAbsolute = new(SiblingTolerance, null, true);

        public static readonly Own RelativeOnly = new(null, 0.0003m, false);

        public static readonly Own AbsoluteOrRelative = new(2m, 0.00005m, false);

        public string Json => "{ "
            + string.Join(", ", new[] { Absolute is { } absolute ? "\"absolute\": " + absolute.ToInvariant() : "", Relative is { } relative ? "\"relative\": " + relative.ToInvariant() : "", Conditional ? "\"when\": " + GateHolds : "" }.Where(part => part.Length > 0))
            + " }";

        public string Describe() => (Conditional ? "conditional " : "")
            + string.Join(" or ", new[] { Absolute is { } absolute ? "absolute " + absolute.ToInvariant() : "", Relative is { } relative ? "relative " + relative.ToInvariant() : "" }.Where(part => part.Length > 0));
    }

    // How a term is declared and compared, and how net cash names its attribution.
    // A friendly shape takes the rows the release can explain: a gate that is open on nearly every row, an asset class it prices, a side it signs, and no offset.
    // A sibling shape writes a numeric tolerance beside "attributed" (Beside, or Own.Plain when none is given). Attributed false leaves "attributed" out: the twin of a shape, to see what the field would be without it.
    public sealed record Shape(Role Quantity, Role Price, Role Accrued, Role Fees, bool Sibling, Selector Asset = Selector.Written, Selector Side = Selector.Written, Order Order = Order.Declared, bool Friendly = false, Own? Beside = null, bool Attributed = true)
    {
        // The tolerance the field has of its own, or none.
        public Own? Tolerance => Sibling ? Beside ?? Own.Plain : null;

        public string Describe() => $"quantity {Quantity}, price {Price}, accrued {Accrued}, fees {Fees}, {(Tolerance is { } own ? "sibling " + own.Describe() : "inside")}, asset {Asset}, side {Side}, order {Order}{(Friendly ? ", friendly rows" : "")}{(Attributed ? "" : ", no attributed")}";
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

    private static readonly string[] Columns = ["Id", "Ref", "Side", "Side2", "Kind", "Kind2", "Qty", "Px", "Accrued", "Fee", "Net", "Gate"];

    private sealed record Row(string Id, string Ref, string Side, string Side2, string Kind, string Kind2, string Qty, string Px, string Accrued, string Fee, string Net, string Gate);

    private static readonly SourceMap<Row> Map = new SourceMap<Row>()
        .Text("Id", row => row.Id).Text("Ref", row => row.Ref).Text("Side", row => row.Side).Text("Side2", row => row.Side2).Text("Kind", row => row.Kind).Text("Kind2", row => row.Kind2)
        .Text("Qty", row => row.Qty).Text("Px", row => row.Px).Text("Accrued", row => row.Accrued).Text("Fee", row => row.Fee).Text("Net", row => row.Net).Text("Gate", row => row.Gate);

    private static string Text(decimal? amount, CultureInfo culture, string format = "0.00") => amount?.ToString(format, culture) ?? "";

    private const string GateHolds = "{ \"field\": \"Gate\", \"equals\": \"Y\" }";

    private const string GateIsN = "{ \"field\": \"Gate\", \"equals\": \"N\" }";

    private static string Rule(string rule, string from, string to, string? when = null) =>
        "{ \"rule\": \"" + rule + "\", \"from\": \"" + from + "\", \"to\": \"" + to + "\"" + (when is null ? "" : ", \"when\": " + when) + " }";

    private static string DiffOf(Role role, string field, string tolerance) => role switch
    {
        Role.Compared or Role.Gated or Role.Inferred or Role.AbsentColumn => $"\"{field}\": {{ \"tolerance\": {{ \"absolute\": {tolerance} }} }}, ",
        Role.Exempt or Role.ExemptGated => $"\"{field}\": {{ \"applicableWhen\": {NeverHolds} }}, ",
        Role.ProRata => $"\"{field}\": {{ \"attributed\": \"trading.proRataToQuantity\" }}, ",
        _ => "",
    };

    private static string FieldOf(Role role, string name, int scale) => role switch
    {
        Role.Undeclared => "",
        Role.Identity => Field(name, "Decimal", "Identity", scale),
        Role.Text => Field(name, "Text", "Economic"),
        _ => Field(name, "Decimal", "Economic", scale),
    };

    // The rule that writes a term in the parse phase, or in the identify phase for a term declared Text.
    private static (string Identify, string Parse) TermRule(Role role, string column, string field) => role switch
    {
        Role.Undeclared or Role.Inferred => ("", ""),
        Role.Gated or Role.ExemptGated => ("", Rule("decimal.parse", column, field, GateHolds)),
        Role.AbsentColumn => ("", Number("Nope", field)),
        Role.Text => (Rule("text.copy", column, field), ""),
        _ => ("", Number(column, field)),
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
        Selector.Text => Rule("text.copy", column, field),
        Selector.Gated => Rule("symbol.map", column, field, GateHolds),
        Selector.AbsentColumn => Symbol("Nope", field),
        Selector.TwoWriters => Rule("symbol.map", column, field, GateHolds) + ", " + Rule("symbol.map", column + "2", field, GateIsN),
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
        string[] columns = ["Qty", "Px", "Accrued", "Fee"];
        var terms = names.Select(name => (Name: name, Json: FieldOf(RoleOf(shape, name), name, ScaleOf(name)))).Where(term => term.Json.Length > 0).ToArray();
        var target = proRata ? "Amount" : "NetCash";
        var net = (Name: target, Json: Field(target, "Decimal", "Economic", 2));
        var gated = shape.Tolerance is { Conditional: true };
        var selectors = Present([SelectorField(shape.Side, "Side"), SelectorField(shape.Asset, "AssetClass"), gated ? Field("Gate", "Symbol", "Identity") : ""]);
        var fields = (string[])[KeyField, .. InOrder(shape.Order, selectors, terms, net)];
        var termRules = names.Select((name, index) => TermRule(RoleOf(shape, name), columns[index], name)).ToArray();
        var identify = Present([KeyRule, SelectorRule(shape.Side, "Side", "Side"), SelectorRule(shape.Asset, "Kind", "AssetClass"), gated ? Symbol("Gate", "Gate") : "", .. termRules.Select(rule => rule.Identify)]);
        var parse = Present([.. termRules.Select(rule => rule.Parse), Number("Net", target)]);
        var derive = proRata || shape.Fees is not Role.Inferred ? [] : (string[])["{ \"rule\": \"fees.inferFromNet\", \"to\": \"Fees\" }"];
        // A rule that reads a column the source does not have is refused when the profile lists the columns, so the profile of such a shape lists none.
        var listed = ReadsAbsentColumn(shape) ? "" : ", \"columns\": [ " + Listed(Columns) + " ]";
        var attribution = proRata ? "trading.proRataToQuantity" : "trading.netCash";
        var attributed = (shape.Tolerance, shape.Attributed) switch
        {
            ({ } own, true) => $"\"{target}\": {{ \"attributed\": \"{attribution}\", \"tolerance\": {own.Json} }}",
            ({ } own, false) => $"\"{target}\": {{ \"tolerance\": {own.Json} }}",
            (null, true) => $"\"{target}\": {{ \"tolerance\": {{ \"attributed\": \"{attribution}\" }} }}",
            (null, false) => $"\"{target}\": {{ }}",
        };
        var diff = string.Concat(names.Select(name => DiffOf(RoleOf(shape, name), name, name is "Price" ? "0.05" : "1"))) + attributed;
        var side = "{ \"identify\": [ " + string.Join(", ", identify) + " ], \"parse\": [ " + string.Join(", ", parse) + " ], \"derive\": [ " + string.Join(", ", derive) + " ] }";
        return "{ \"formatVersion\": 1, \"profileId\": \"issue-73\", \"version\": \"1.0.0\", \"culture\": \"" + culture.Name + "\",\n"
            + "  \"sources\": { \"left\": { \"rowKey\": \"Id\"" + listed + " }, \"right\": { \"rowKey\": \"Id\"" + listed + " } },\n"
            + "  \"fields\": [ " + string.Join(", ", fields) + " ],\n"
            + "  \"normalization\": { \"left\": " + side + ", \"right\": " + side + " },\n"
            + "  \"paths\": [ { \"id\": \"all\", \"route\": { \"rule\": \"route.all\" }, \"passes\": [ { \"id\": \"P1\", \"pass\": \"match.naturalKey\", \"key\": [ \"TradeId\" ] } ], \"diff\": { \"fields\": { " + diff + " } } } ]\n}";
    }

    private static bool ReadsAbsentColumn(Shape shape) =>
        shape.Asset is Selector.AbsentColumn || shape.Side is Selector.AbsentColumn || shape.Quantity is Role.AbsentColumn || shape.Price is Role.AbsentColumn || shape.Accrued is Role.AbsentColumn || shape.Fees is Role.AbsentColumn;

    public static Role RoleOf(Shape shape, string name) => name switch { "Quantity" => shape.Quantity, "Price" => shape.Price, "Accrued" => shape.Accrued, _ => shape.Fees };

    private static int ScaleOf(string name) => name switch { "Quantity" => 0, _ => 2 };

    private static string Listed(string[] columns) => string.Join(", ", columns.Select(name => "\"" + name + "\""));

    public static decimal Zero(decimal? amount) => amount ?? 0m;

    // Whether a rule wrote the term on a row with this gate. A term the profile does not declare, or that a derive rule writes, is not written by a parse rule.
    public static bool TermWritten(Role role, string gate) => role switch
    {
        Role.Undeclared or Role.Inferred or Role.AbsentColumn => false,
        Role.Gated or Role.ExemptGated => gate is "Y",
        _ => true,
    };

    // Whether a rule wrote the selector on a row with this gate.
    public static bool SelectorWritten(Selector selector, string gate) => selector switch
    {
        Selector.Undeclared or Selector.AbsentColumn => false,
        Selector.Gated => gate is "Y",
        Selector.TwoWriters => gate is "Y" or "N",
        _ => true,
    };

    // What the net cash the rows state is built from, as the release reads it: a term no rule wrote, or declared Text, is read as 0. A fee fees.inferFromNet gives is the fee the rows state.
    private static decimal Read(Role role, string gate, decimal? amount) =>
        role is Role.Text || (role is not Role.Inferred && !TermWritten(role, gate)) ? 0m : Zero(amount);

    // The asset class or the side of a row as the release reads it: the left row's, or the right row's when the left holds none.
    private static string? Chosen(Selector selector, (string Left, string Right) value, (string Left, string Right) gate) =>
        (SelectorWritten(selector, gate.Left) && value.Left.Length > 0 ? value.Left : null) ?? (SelectorWritten(selector, gate.Right) && value.Right.Length > 0 ? value.Right : null);

    // The sign the fee takes in the net cash the rows state.
    public static decimal FeeSign(Case grid) => Chosen(grid.Shape.Side, grid.Side, grid.Gate) is "SELL" or "REC_FIXED" or "REC" ? -1m : 1m;

    // The net cash the right row states less the net cash the left row states: the difference the release's arithmetic expects, and the offset.
    public static decimal NetDifference(Case grid)
    {
        var shape = grid.Shape;
        var divisor = Chosen(shape.Asset, grid.Asset, grid.Gate) is "Bond" ? 100m : 1m;
        decimal Principal(decimal quantity, decimal price) => decimal.Round(quantity * price / divisor, 2, MidpointRounding.ToEven);
        decimal Left(Role role, decimal? amount) => Read(role, grid.Gate.Left, amount);
        decimal Right(Role role, decimal? amount) => Read(role, grid.Gate.Right, amount);
        var delta = Principal(Right(shape.Quantity, grid.Quantity.Right), Right(shape.Price, grid.Price.Right)) - Principal(Left(shape.Quantity, grid.Quantity.Left), Left(shape.Price, grid.Price.Left))
            + Right(shape.Accrued, grid.Accrued.Right) - Left(shape.Accrued, grid.Accrued.Left) + (FeeSign(grid) * (Right(shape.Fees, grid.Fees.Right) - Left(shape.Fees, grid.Fees.Left)));
        return decimal.Round(delta, 2, MidpointRounding.ToEven) + grid.Offset;
    }

    private const decimal LeftNet = 10_000m;

    // The amount of the explained field on each row: the net cash the rows state, or the amount a pro rata case states.
    public static (decimal? Left, decimal? Right) Nets(Case grid) =>
        grid.Amount is { } amount ? (amount.Left, amount.Right) : (LeftNet, LeftNet + NetDifference(grid));

    private static (Row Left, Row Right) Rows(Case grid)
    {
        var culture = grid.Culture;
        var (netLeft, netRight) = Nets(grid);
        return (
            new Row("C" + grid.Key, "T" + grid.Key, grid.Side.Left, grid.Side.Left, grid.Asset.Left, grid.Asset.Left, Text(grid.Quantity.Left, culture, "0"), Text(grid.Price.Left, culture), Text(grid.Accrued.Left, culture), Text(grid.Fees.Left, culture), Text(netLeft, culture), grid.Gate.Left),
            new Row("C" + grid.Key, "T" + grid.Key, grid.Side.Right, grid.Side.Right, grid.Asset.Right, grid.Asset.Right, Text(grid.Quantity.Right, culture, "0"), Text(grid.Price.Right, culture), Text(grid.Accrued.Right, culture), Text(grid.Fees.Right, culture), Text(netRight, culture), grid.Gate.Right));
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

    // Every way a term can be declared, compared and written, beside the roles above.
    private static readonly Role[] QuantityPriceRoles = [Role.Compared, Role.Exempt, Role.Identity, Role.Gated, Role.Text, Role.AbsentColumn];

    private static readonly Role[] AccruedAllRoles = [Role.Compared, Role.Exempt, Role.Identity, Role.Undeclared, Role.Gated, Role.ExemptGated, Role.Text, Role.AbsentColumn];

    private static readonly Role[] FeesAllRoles = [.. AccruedAllRoles, Role.Inferred, Role.ProRata];

    private static readonly Selector[] SelectorsAll = [Selector.Written, Selector.Undeclared, Selector.Gated, Selector.Text, Selector.AbsentColumn, Selector.TwoWriters];

    // The fee is inferred from the accrued, the quantity and the price, so those are declared and written by a rule that reads a column, and a fee explained pro rata follows a compared quantity.
    private static bool Valid(Shape shape) =>
        (shape.Fees is not Role.Inferred
            || (shape.Accrued is Role.Compared or Role.Exempt or Role.Identity or Role.Gated or Role.ExemptGated
                && shape.Quantity is Role.Compared or Role.Exempt or Role.Identity
                && shape.Price is Role.Compared or Role.Exempt or Role.Identity
                && shape.Asset is not Selector.Undeclared && shape.Side is not Selector.Undeclared))
        && (shape.Fees is not Role.ProRata || shape.Quantity is Role.Compared);

    // The shapes the grid samples by a fixed stride from the product of every term and selector declaration (too large to run whole), and how many.
    public const int SampledShapes = 1_200;

    // A second sample of the same product, run on friendly rows, so that the explanations the release gave and the rule leaves available are numerous too.
    public const int FriendlyShapes = 600;

    // The shapes that give the field a tolerance of its own beside "attributed" that is not the plain absolute one, sampled by a fixed stride from the same product,
    // on the rows as they come and on friendly rows.
    public const int ToleranceSampledShapes = 600;

    public const int ToleranceFriendlyShapes = 300;

    private static readonly Own[] OwnTolerances = [Own.ConditionalAbsolute, Own.RelativeOnly, Own.AbsoluteOrRelative];

    private static readonly Order[] SampledOrders = [Order.Declared, Order.NetCashFirst, Order.Declared, Order.FeesAfterNetCash, Order.Declared, Order.Reversed];

    private static int Coprime(int near, int total)
    {
        var candidate = Math.Max(near | 1, 3);
        while (System.Numerics.BigInteger.GreatestCommonDivisor(candidate, total) != 1)
            candidate += 2;
        return candidate;
    }

    // The shapes of net cash, each with the number of cases it takes. Seven families: every term role with the selectors written as before;
    // every selector declaration with quantity and price compared; the orders the fields are declared in; each of the newer ways to
    // declare a term or a selector, one at a time; a sample of the product of all of them, on the rows as they come and on friendly rows;
    // and the three tolerances beside "attributed" that are not the plain absolute one (an absolute one with a condition of its own, a
    // relative one, an absolute one or a relative one), as a small product and as two samples of the large one.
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
        var baseline = new Shape(Role.Compared, Role.Compared, Role.Compared, Role.Compared, false);
        var oneAtATime =
            from sibling in new[] { false, true }
            from shape in new[]
            {
                baseline with { Quantity = Role.Gated }, baseline with { Quantity = Role.Text }, baseline with { Quantity = Role.AbsentColumn },
                baseline with { Price = Role.Gated }, baseline with { Price = Role.Text }, baseline with { Price = Role.AbsentColumn },
                baseline with { Accrued = Role.ExemptGated }, baseline with { Accrued = Role.Text }, baseline with { Accrued = Role.AbsentColumn },
                baseline with { Fees = Role.ExemptGated }, baseline with { Fees = Role.Text }, baseline with { Fees = Role.AbsentColumn },
                baseline with { Asset = Selector.AbsentColumn }, baseline with { Asset = Selector.TwoWriters },
                baseline with { Side = Selector.AbsentColumn }, baseline with { Side = Selector.TwoWriters },
            }
            select shape with { Sibling = sibling };
        var product = (
            from quantity in QuantityPriceRoles
            from price in QuantityPriceRoles
            from accrued in AccruedAllRoles
            from fees in FeesAllRoles
            from asset in SelectorsAll
            from side in SelectorsAll
            from sibling in new[] { false, true }
            select new Shape(quantity, price, accrued, fees, sibling, asset, side)).Where(Valid).ToArray();
        var stride = Coprime(product.Length / SampledShapes, product.Length);
        var sampled = Enumerable.Range(0, SampledShapes).Select(step => product[(int)((long)step * stride % product.Length)] with { Order = SampledOrders[step % SampledOrders.Length] });
        var friendlyStride = Coprime((product.Length / SampledShapes) + 2, product.Length);
        var friendly = Enumerable.Range(0, FriendlyShapes).Select(step => product[(int)((((long)step * friendlyStride) + 1) % product.Length)] with { Friendly = true });
        var tolerant = (
            from own in OwnTolerances
            from accrued in new[] { Role.Compared, Role.Exempt, Role.Gated }
            from fees in new[] { Role.Compared, Role.Exempt, Role.Gated, Role.Inferred }
            from asset in new[] { Selector.Written, Selector.Undeclared, Selector.Gated }
            from side in new[] { Selector.Written, Selector.Undeclared, Selector.TwoWriters }
            select new Shape(Role.Compared, Role.Compared, accrued, fees, true, asset, side, Beside: own)).Where(Valid);
        var toleranceStride = Coprime((product.Length / ToleranceSampledShapes) + 4, product.Length);
        var toleranceSampled = Enumerable.Range(0, ToleranceSampledShapes).Select(step => product[(int)((((long)step * toleranceStride) + 2) % product.Length)] with { Sibling = true, Beside = OwnTolerances[step % OwnTolerances.Length], Order = SampledOrders[step % SampledOrders.Length] });
        var toleranceFriendlyStride = Coprime((product.Length / ToleranceSampledShapes) + 6, product.Length);
        var toleranceFriendly = Enumerable.Range(0, ToleranceFriendlyShapes).Select(step => product[(int)((((long)step * toleranceFriendlyStride) + 3) % product.Length)] with { Sibling = true, Beside = OwnTolerances[step % OwnTolerances.Length], Friendly = true });
        return terms.Where(Valid).Select(shape => (Shape: shape, Cases: 60))
            .Concat(selectors.Where(Valid).Select(shape => (Shape: shape, Cases: 30)))
            .Concat(orders.Where(Valid).Select(shape => (Shape: shape, Cases: 40)))
            .Concat(oneAtATime.Where(Valid).Select(shape => (Shape: shape, Cases: 60)))
            .Concat(sampled.Select(shape => (Shape: shape, Cases: 30)))
            .Concat(friendly.Select(shape => (Shape: shape, Cases: 30)))
            .Concat(tolerant.Select(shape => (Shape: shape, Cases: 30)))
            .Concat(toleranceSampled.Select(shape => (Shape: shape, Cases: 30)))
            .Concat(toleranceFriendly.Select(shape => (Shape: shape, Cases: 30)));
    }

    // Pro rata: the quantity is compared, exempt, or declared with role Identity. A root the profile does not declare is a compile error.
    public static IEnumerable<Shape> ProRataShapes() =>
        from quantity in Roles3
        from sibling in new[] { false, true }
        select new Shape(quantity, Role.Compared, Role.Compared, Role.Compared, sibling);

    private static readonly (decimal? Left, decimal? Right)[] Quantities = [(100m, 100m), (100m, 101m), (100m, 150m), (null, null)];

    private static readonly (decimal? Left, decimal? Right)[] Prices = [(10m, 10m), (10m, 10.01m), (10m, 10.50m), (null, null)];

    private static readonly (decimal? Left, decimal? Right)[] Accruals = [(0m, 0m), (5m, 5m), (0m, 5m), (null, null), (null, 0m), (5m, null), (5m, 5.50m)];

    private static readonly (decimal? Left, decimal? Right)[] Fees = [(0m, 0m), (1m, 1m), (0m, 0.50m), (0m, 5m), (null, null), (null, 0m), (1m, 1.01m), (2m, 3m)];

    private static readonly (string Left, string Right)[] Assets = [("Equity", "Equity"), ("Bond", "Bond"), ("Equity", "Bond"), ("", ""), ("Equity", ""), ("Corporate", "Corporate"), ("FUT", "FUT"), ("Swap", "Swap")];

    private static readonly (string Left, string Right)[] Sides = [("BUY", "BUY"), ("SELL", "SELL"), ("BUY", "SELL"), ("", ""), ("BUY", ""), ("REC", "REC")];

    private static readonly decimal[] Offsets = [0m, 1m];

    // The gate of each row: both open, both shut, one of each, neither of the two exclusive writers reaches either, or only one row is reached.
    private static readonly (string Left, string Right)[] Gates = [("Y", "Y"), ("N", "N"), ("Y", "N"), ("Z", "Z"), ("Y", "Z")];

    private static readonly (string Left, string Right)[] FriendlyAssets = [("Equity", "Equity"), ("Bond", "Bond"), ("Corporate", "Corporate"), ("Swap", "Swap")];

    private static readonly (string Left, string Right)[] FriendlySides = [("BUY", "BUY"), ("SELL", "SELL"), ("REC", "REC"), ("", "")];

    private static readonly decimal[] FriendlyOffsets = [0m];

    private static readonly (string Left, string Right)[] FriendlyGates = [("Y", "Y"), ("Y", "Y"), ("Y", "Y"), ("N", "N")];

    private const int Perfect = 5003;

    // Every shape and culture takes the same number of cases from the whole product of the row values, spread across it by a
    // stride that shares no factor with its size, so each value of each dimension meets each shape.
    private static IEnumerable<Case> NetCashCases(Shape shape, CultureInfo culture, int shapeIndex, int perShape)
    {
        var assets = shape.Friendly ? FriendlyAssets : Assets;
        var sides = shape.Friendly ? FriendlySides : Sides;
        var offsets = shape.Friendly ? FriendlyOffsets : Offsets;
        var gates = shape.Friendly ? FriendlyGates : Gates;
        var radices = new[] { Quantities.Length, Prices.Length, Accruals.Length, Fees.Length, assets.Length, sides.Length, offsets.Length, gates.Length };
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

            return new Case($"{shapeIndex}x{step}", shape, Quantities[digits[0]], Prices[digits[1]], Accruals[digits[2]], Fees[digits[3]], assets[digits[4]], sides[digits[5]], offsets[digits[6]], culture, gates[digits[7]]);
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

    // Explained: net cash cases the release explained that the field's own tolerance does not accept. Declined: of those, the ones the rule says are no longer explained.
    // WithoutExampleKind: less favourable fields that carry none of the example kinds, which the rule allows. BrokenLess and BrokenConverse count the offenders of the two directions of the rule.
    public sealed record Report(int Cases, int Refused, int Equal, int Less, int More, int AttributionDiffers, int OtherDiffers, string[] Offenders, Dictionary<string, int> Kinds, Dictionary<string, int> Alone, Finding[] LessFavourable)
    {
        public int Explained { get; init; }

        public int Declined { get; init; }

        public int WithoutExampleKind { get; init; }

        public int BrokenLess { get; init; }

        public int BrokenConverse { get; init; }

        // The net cash fields less favourable only because the condition of the tolerance beside "attributed" does not hold on the entry.
        public int FromConditionalTolerance { get; init; }

        // For each tolerance beside "attributed" that is not the plain absolute one, how the net cash differences of its cases stand against it.
        public Dictionary<string, int> Tolerances { get; init; } = [];

        // For each reason the rule gives, how many of the declined explanations carry it.
        public Dictionary<string, int> Reasons { get; init; } = [];

        // The explanations the release gave and the rule leaves available, by each way of declaring or writing an input that the case carries: the rule's other side, which the grid must reach too.
        public Dictionary<string, int> Available { get; init; } = [];
    }

    // Compares two runs of the grid, the release before the read contract and the registered attributions.
    public static Report Compare(bool proRata, int perShape, Run before, Run now)
    {
        var offenders = new List<string>();
        var less = new List<Finding>();
        var reasons = new Dictionary<string, int>(StringComparer.Ordinal);
        var available = new Dictionary<string, int>(StringComparer.Ordinal);
        var tolerances = new Dictionary<string, int>(StringComparer.Ordinal);
        int cases = 0, refused = 0, equal = 0, lessCount = 0, more = 0, attributionDiffers = 0, other = 0, explained = 0, declined = 0, brokenLess = 0, brokenConverse = 0, fromConditional = 0;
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
                        if (name is "NetCash" && grid.Shape.Tolerance is { Conditional: true } && Issue73FormatOneRule.Accepts(grid, nowSeen.Delta, ignoreCondition: true))
                            fromConditional++;
                        less.Add(new Finding(grid, name, wasSeen.Outcome, nowSeen.Outcome, wasSeen.AttributedTo, nowSeen.AttributedTo, nowSeen.Delta));
                        if (proRata || name is not "NetCash" || Issue73FormatOneRule.ExplainedByTheRelease(grid, wasSeen) is false || Issue73FormatOneRule.Unavailable(grid) is false || Issue73FormatOneRule.IsBreakWithNoRoots(nowSeen) is false)
                        {
                            brokenLess++;
                            offenders.Add($"RULE (ii) LESS FAVOURABLE BUT THE RULE DOES NOT SAY SO {grid.Describe()}: {name} {wasSeen.Outcome} [{wasSeen.AttributedTo}] to {nowSeen.Outcome} [{nowSeen.AttributedTo}]");
                        }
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

                if (proRata is false && grid.Shape.Tolerance is { } own && own != Own.Plain && NetDifference(grid) is var difference && difference != 0m)
                {
                    var how = Issue73FormatOneRule.Accepts(grid, difference) ? "accepts"
                        : own.Conditional && Issue73FormatOneRule.Accepts(grid, difference, ignoreCondition: true) ? "would accept if its condition held"
                        : "does not accept";
                    var tally = $"{own.Describe()}, {how}";
                    tolerances[tally] = tolerances.GetValueOrDefault(tally) + 1;
                }

                if (proRata is false)
                {
                    var wasNet = beforeFields.GetValueOrDefault("NetCash") ?? new Seen(FieldOutcome.Exact, "", 0m);
                    var nowNet = nowFields.GetValueOrDefault("NetCash") ?? new Seen(FieldOutcome.Exact, "", 0m);
                    if (Issue73FormatOneRule.ExplainedByTheRelease(grid, wasNet))
                    {
                        explained++;
                        if (Issue73FormatOneRule.Unavailable(grid))
                        {
                            declined++;
                            foreach (var reason in Issue73FormatOneRule.Reasons(grid).Distinct(StringComparer.Ordinal))
                                reasons[reason] = reasons.GetValueOrDefault(reason) + 1;
                            if (Issue73FormatOneRule.IsBreakWithNoRoots(nowNet) is false)
                            {
                                brokenConverse++;
                                offenders.Add($"RULE (iii) THE RULE SAYS THE EXPLANATION IS UNAVAILABLE, BUT NET CASH IS {nowNet.Outcome} [{nowNet.AttributedTo}] {grid.Describe()}");
                            }
                        }
                        else
                        {
                            foreach (var way in Declarations(grid))
                                available[way] = available.GetValueOrDefault(way) + 1;
                        }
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
        foreach (var finding in less.Where(InsideItsOwnTolerance))
            offenders.Add($"LESS FAVOURABLE INSIDE ITS OWN TOLERANCE {finding.Case.Describe()}: {finding.Field} {finding.Before} to {finding.Now}, delta {finding.Delta.ToInvariant()}");
        return new Report(cases, refused, equal, lessCount, more, attributionDiffers, other, [.. offenders], kinds, alone, [.. less])
        {
            Explained = explained,
            Declined = declined,
            WithoutExampleKind = less.Count(finding => Kinds(finding).Length == 0),
            BrokenLess = brokenLess,
            BrokenConverse = brokenConverse,
            FromConditionalTolerance = fromConditional,
            Tolerances = tolerances,
            Reasons = reasons,
            Available = available,
        };
    }

    // The kinds docs/RESULTS.md gives as examples of the rule, each of which the grid must reach on its own. They name the cause the case carries; the rule decides, not the list.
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
        "quantity or price compared but not written on the row",
        "exempt accrued or fees not written on the row",
        "term declared Text",
        "term read from a column the source lacks",
        "asset class read from a column the source lacks",
        "side read from a column the source lacks",
    ];

    // The ways the case declares or writes an input that are not the plain ones: a term or a selector the grid varies.
    public static string[] Declarations(Case grid)
    {
        var shape = grid.Shape;
        var roles = new[] { ("quantity", shape.Quantity), ("price", shape.Price), ("accrued", shape.Accrued), ("fees", shape.Fees) }
            .Where(pair => pair.Item2 is not Role.Compared).Select(pair => pair.Item1 + " " + pair.Item2);
        var selectors = new[] { ("asset class", shape.Asset), ("side", shape.Side) }
            .Where(pair => pair.Item2 is not Selector.Written).Select(pair => pair.Item1 + " " + pair.Item2);
        return [.. roles, .. selectors];
    }

    private static bool Differ(decimal? left, decimal? right) => Zero(left) != Zero(right);

    // A field that its own tolerance accepts keeps the outcome the release gave, so it is never a less favourable result.
    private static bool InsideItsOwnTolerance(Finding finding) =>
        Issue73FormatOneRule.Accepts(finding.Case, finding.Delta);

    // What a selector holds on each row: null when no rule wrote it, which is every row of an undeclared one and a row the gate shuts out of a gated one.
    private static (string? Left, string? Right) Held(Selector selector, (string Left, string Right) value, (string Left, string Right) gate) =>
        (SelectorWritten(selector, gate.Left) ? value.Left : null, SelectorWritten(selector, gate.Right) ? value.Right : null);

    // The fee the profile compares as the rows state it, or as fees.inferFromNet gives it: whether it moves between the sides.
    public static bool FeeMoves(Case grid) =>
        grid.Shape.Fees is Role.Inferred
            ? (FeeSign(grid) * (Zero(grid.Fees.Right) - Zero(grid.Fees.Left))) + grid.Offset != 0m
            : Differ(grid.Fees.Left, grid.Fees.Right);

    private static readonly string[] KnownSides = ["BUY", "SELL", "PAY_FIXED", "REC_FIXED"];

    // fees.inferFromNet gives no fee for a side it does not know, an asset class with no principal, or an accrued it cannot take as zero.
    public static bool CannotInfer(Case grid, bool left)
    {
        var shape = grid.Shape;
        var gate = left ? grid.Gate.Left : grid.Gate.Right;
        var asset = SelectorWritten(shape.Asset, gate) ? (left ? grid.Asset.Left : grid.Asset.Right) : null;
        var side = SelectorWritten(shape.Side, gate) ? (left ? grid.Side.Left : grid.Side.Right) : null;
        var accrued = TermWritten(shape.Accrued, gate) ? (left ? grid.Accrued.Left : grid.Accrued.Right) : null;
        return asset is not ("Bond" or "Equity" or "Forward") || KnownSides.Contains(side, StringComparer.Ordinal) is false
            || (accrued is null && asset is not ("Equity" or "Forward"));
    }

    // Whether a term holds a text in the case, on either row.
    private static bool HoldsText(Role role, (decimal? Left, decimal? Right) amount) => role is Role.Text && (amount.Left is not null || amount.Right is not null);

    // The example kinds docs/RESULTS.md lists under "Format version 1 results that changed", read from the case and not from the result. They label the cause a case carries and do not decide anything.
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
        if (shape.Accrued is Role.Exempt or Role.ExemptGated && Differ(grid.Accrued.Left, grid.Accrued.Right) && (shape.Accrued is Role.Exempt || shut is false))
            kinds.Add("accrued exempt and differs");
        if (shape.Fees is Role.Exempt or Role.ExemptGated && Differ(grid.Fees.Left, grid.Fees.Right) && (shape.Fees is Role.Exempt || shut is false))
            kinds.Add("fees exempt and differs");
        if (shape.Accrued is Role.Gated && shut)
            kinds.Add("accrued compared but not written on the row");
        if (shape.Fees is Role.Gated && shut)
            kinds.Add("fees compared but not written on the row");
        if ((shape.Quantity is Role.Gated || shape.Price is Role.Gated) && shut)
            kinds.Add("quantity or price compared but not written on the row");
        if ((shape.Accrued is Role.ExemptGated || shape.Fees is Role.ExemptGated) && shut)
            kinds.Add("exempt accrued or fees not written on the row");
        if (HoldsText(shape.Quantity, grid.Quantity) || HoldsText(shape.Price, grid.Price) || HoldsText(shape.Accrued, grid.Accrued) || HoldsText(shape.Fees, grid.Fees))
            kinds.Add("term declared Text");
        if (shape.Quantity is Role.AbsentColumn || shape.Price is Role.AbsentColumn || shape.Accrued is Role.AbsentColumn || shape.Fees is Role.AbsentColumn)
            kinds.Add("term read from a column the source lacks");
        if (shape.Fees is Role.Inferred && (CannotInfer(grid, left: true) || CannotInfer(grid, left: false)))
            kinds.Add("street fee cannot be inferred");
        if (shape.Asset is Selector.Undeclared)
            kinds.Add("asset class not declared");
        else if (shape.Asset is Selector.AbsentColumn)
            kinds.Add("asset class read from a column the source lacks");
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
        else if (shape.Side is Selector.AbsentColumn)
        {
            kinds.Add("side read from a column the source lacks");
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
