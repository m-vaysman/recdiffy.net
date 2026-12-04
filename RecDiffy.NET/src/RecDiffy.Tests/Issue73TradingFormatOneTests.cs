using System.Collections.Immutable;
using System.Globalization;
using RecDiffy.Rules;
using RecDiffy.RulePacks.Trading;

#pragma warning disable CS0618 // The replaced rules are the base these tests compare the registered rules with.

namespace RecDiffy.Tests;

// Issue 73, the trading rules that read a name, format version 1. A profile that is not of format version 2 reads exactly as it
// did: side.resolve, cash.toPerspective, party.resolveLei and party.resolveAlias were repointed to new rules, and each is
// compared here, cell by cell, with the rule it replaced. The comparison covers the values written and why a cell is empty, the
// diagnostics and the trace, over many cells, with and without a field of the same name as the column.
public class Issue73TradingFormatOneTests
{
    private static readonly RuleRegistry Registry = TradingRulePack.AddTo(RuleRegistry.CreateCore());

    private static readonly CultureInfo[] Cultures = [CultureInfo.InvariantCulture, CultureInfo.GetCultureInfo("de-DE")];

    private static readonly object?[] Codes = ["B", "BOT", "BUY", "S", " sell ", "SLD", "P", "PAYFIXED", "REC", "R", "X", "", " ", null, 7, 1.5m];

    private static readonly object?[] Quantities = ["5", "-5", "0", "N/A", "", " ", null, "1,5", "1.5", 5.5d, 2.5f, 5m, -5m, 0m, 7, "99999999999999999999.99"];

    private static readonly object?[] Perspectives = ["DEALER", " DEALER ", "dealer", "INTERNAL", "", null, 5];

    private static readonly object?[] Texts = ["LEI-A", " LEI-A ", "LEI-B", "LEI-Z", "", " ", null, "Acme Corp", "acme corp", 5];

    private static ReferenceDataSet Parties() =>
        ReferenceDataSet.Create(
            "parties",
            new DateOnly(2025, 1, 1),
            "parties",
            new Dictionary<string, string>(StringComparer.Ordinal) { ["LEI-A"] = "ACME", ["LEI-B"] = "BETA" },
            new Dictionary<string, string>(StringComparer.Ordinal) { ["Acme Corp"] = "ACME" },
            ImmutableDictionary<string, string>.Empty);

    private static INormalizationRule Registered(string ruleId, CultureInfo culture, params (string Name, string Value)[] strings)
    {
        var call = new RuleCall(
            ruleId,
            null,
            strings.ToImmutableDictionary(pair => pair.Name, pair => pair.Value, StringComparer.Ordinal),
            ImmutableDictionary<string, IReadOnlyList<string>>.Empty,
            ImmutableDictionary<string, IReadOnlyDictionary<string, string>>.Empty);
        var schema = new FieldSchema([new FieldDeclaration("NetCash", FieldType.Decimal, FieldRole.Economic, 2)]);
        return Registry.TryGet(ruleId, out var registration)
            ? registration.CreateWithSettings(call, schema, new RuleSettings(MidpointMode.ToEven, culture, StrictDateFormats: true))
            : throw new InvalidOperationException(ruleId + " is not registered.");
    }

    private static string Describe(RowContext row) =>
        string.Join("; ", row.Values.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair =>
            pair.Key + "=" + pair.Value.Type + "/" + pair.Value.IsNull + "/" + pair.Value.Number.ToInvariant() + "/" + row.Display(pair.Key) + "/" + row.EmptyReasonOf(pair.Key)))
        + " | " + string.Join("; ", row.Diagnostics.Select(diagnostic => diagnostic.Code + "/" + diagnostic.Severity + "/" + diagnostic.RuleId + "/" + diagnostic.Field + "/" + diagnostic.RawText))
        + " | " + string.Join("; ", row.Traces.Select(trace => trace.RuleId + "/" + trace.Field + "/" + trace.Raw + "/" + trace.Canonical));

    private static RowContext Apply(INormalizationRule rule, RowContext row)
    {
        var next = row;
        rule.Apply(ref next);
        return next;
    }

    private static RowContext Start(params (string Column, object? Value)[] cells) =>
        RowContext.Create("L1", Side.Left, cells.ToDictionary(cell => cell.Column, cell => cell.Value, StringComparer.Ordinal)) with { Reference = Parties() };

    private static RowContext Symbol(RowContext row, string field, string value)
    {
        var (pool, id) = row.Pool.InternSymbol(value);
        return row.WithPool(pool).Write(field, CanonicalCell.FromInterned(FieldType.Symbol, id), "seed", null, value);
    }

    private static RowContext Identifier(RowContext row, string field, string value)
    {
        var (pool, id) = row.Pool.InternIdentifier("PARTY", "", value);
        return row.WithPool(pool).Write(field, CanonicalCell.FromInterned(FieldType.Identifier, id), "seed", null, value);
    }

    private static RowContext Number(RowContext row, string field, decimal value) =>
        row.Write(field, CanonicalCell.FromDecimal(value), "seed", null, null);

    private static RowContext Empty(RowContext row, string field, FieldType type, EmptyReason reason) =>
        row.Write(field, CanonicalCell.Null(type, reason), "seed", null, null);

    private static string[] Differences(Func<INormalizationRule> replaced, Func<INormalizationRule> current, IEnumerable<(string Label, RowContext Row)> rows) =>
        [.. rows
            .Select(entry => (entry.Label, Replaced: Describe(Apply(replaced(), entry.Row)), Current: Describe(Apply(current(), entry.Row))))
            .Where(pair => string.Equals(pair.Replaced, pair.Current, StringComparison.Ordinal) is false)
            .Select(pair => "[" + pair.Label + "] replaced: " + pair.Replaced + " current: " + pair.Current)];

    private static IEnumerable<(string Label, RowContext Row)> SideRows()
    {
        Func<RowContext, RowContext>[] seeds =
        [
            row => row,
            row => Symbol(Symbol(Number(row, "Qty", -7m), "Code", "S"), "Persp", "DEALER"),
            row => Symbol(Empty(Empty(row, "Qty", FieldType.Decimal, EmptyReason.Unreadable), "Code", FieldType.Symbol, EmptyReason.BlankInSource), "Persp", "INTERNAL"),
        ];
        string?[] assets = [null, "Swap", "Equity"];
        return from code in Codes
               from quantity in Quantities
               from perspective in Perspectives
               from seed in seeds.Select((seed, index) => (seed, index))
               from asset in assets
               select (
                   code + " | " + quantity + " | " + perspective + " | seed " + seed.index + " | " + asset,
                   asset is null ? seed.seed(Start(("Code", code), ("Qty", quantity), ("Persp", perspective))) : Symbol(seed.seed(Start(("Code", code), ("Qty", quantity), ("Persp", perspective))), "AssetClass", asset));
    }

    [Fact]
    public void Side_resolve_in_format_1_equals_the_rule_it_replaced()
    {
        var differences = (from culture in Cultures
                           from invert in new string?[] { null, "DEALER" }
                           select Differences(
                               () => new CultureSideResolveRule("Code", "Qty", invert, "Persp", "AssetClass", culture.NumberFormat),
                               () => invert is null
                                   ? Registered("side.resolve", culture, ("code", "Code"), ("quantity", "Qty"), ("perspective", "Persp"))
                                   : Registered("side.resolve", culture, ("code", "Code"), ("quantity", "Qty"), ("invertWhen", invert), ("perspective", "Persp")),
                               SideRows())).SelectMany(found => found).ToArray();

        Assert.Empty(differences);
    }

    [Fact]
    public void Side_resolve_in_format_1_with_the_default_perspective_and_asset_equals_the_rule_it_replaced()
    {
        var rows = from code in Codes
                   from perspective in Perspectives
                   select (code + " | " + perspective, Start(("Code", code), ("Qty", "5"), ("Reporting_Perspective", perspective)));

        var differences = Differences(
            () => new CultureSideResolveRule("Code", "Qty", "DEALER", "Reporting_Perspective", "AssetClass", CultureInfo.InvariantCulture.NumberFormat),
            () => Registered("side.resolve", CultureInfo.InvariantCulture, ("code", "Code"), ("quantity", "Qty"), ("invertWhen", "DEALER")),
            rows);

        Assert.Empty(differences);
    }

    [Fact]
    public void Cash_to_perspective_in_format_1_equals_the_rule_it_replaced()
    {
        Func<RowContext, RowContext>[] amounts =
        [
            row => row,
            row => Number(row, "NetCash", 100m),
            row => Number(row, "NetCash", 0m),
            row => Number(row, "NetCash", -5.5m),
            row => Empty(row, "NetCash", FieldType.Decimal, EmptyReason.BlankInSource),
            row => Symbol(row, "NetCash", "text"),
        ];
        Func<RowContext, RowContext>[] fields =
        [
            row => row,
            row => Symbol(row, "Persp", "DEALER"),
            row => Symbol(row, "Persp", "INTERNAL"),
            row => Empty(row, "Persp", FieldType.Symbol, EmptyReason.ConditionUnknown),
        ];
        var rows = from perspective in Perspectives
                   from amount in amounts.Select((amount, index) => (amount, index))
                   from field in fields.Select((field, index) => (field, index))
                   select (perspective + " | " + amount.index + " | " + field.index, field.field(amount.amount(Start(("Persp", perspective)))));

        var differences = Differences(
            () => new CashToPerspectiveRule("NetCash", "Persp", "DEALER"),
            () => Registered("cash.toPerspective", CultureInfo.InvariantCulture, ("to", "NetCash"), ("perspective", "Persp"), ("invertWhen", "DEALER")),
            rows);

        Assert.Empty(differences);
    }

    [Fact]
    public void Party_resolve_lei_in_format_1_equals_the_rule_it_replaced()
    {
        Func<RowContext, RowContext>[] seeds =
        [
            row => row,
            row => Symbol(row, "Lei", "LEI-B"),
            row => Empty(row, "Lei", FieldType.Symbol, EmptyReason.ConditionUnknown),
            row => Identifier(row, "Counterparty", "OLD"),
        ];
        var rows = from text in Texts
                   from seed in seeds.Select((seed, index) => (seed, index))
                   select (text + " | " + seed.index, seed.seed(Start(("Lei", text))));

        var differences = Differences(
            () => new PartyLeiRule("Lei", "Counterparty"),
            () => Registered("party.resolveLei", CultureInfo.InvariantCulture, ("from", "Lei"), ("to", "Counterparty")),
            rows);

        Assert.Empty(differences);
    }

    [Fact]
    public void Party_resolve_alias_in_format_1_equals_the_rule_it_replaced()
    {
        Func<RowContext, RowContext>[] seeds =
        [
            row => row,
            row => Symbol(row, "Name", "Acme Corp"),
            row => Identifier(row, "Counterparty", "OLD"),
            row => Empty(row, "Counterparty", FieldType.Identifier, EmptyReason.BlankInSource),
            row => Empty(row, "Counterparty", FieldType.Identifier, EmptyReason.ConditionUnknown),
            row => Empty(row, "Counterparty", FieldType.Identifier, EmptyReason.NeverWritten),
        ];
        var rows = from text in Texts
                   from seed in seeds.Select((seed, index) => (seed, index))
                   select (text + " | " + seed.index, seed.seed(Start(("Name", text))));

        var differences = Differences(
            () => new FallbackPartyAliasRule("Name", "Counterparty"),
            () => Registered("party.resolveAlias", CultureInfo.InvariantCulture, ("from", "Name"), ("to", "Counterparty")),
            rows);

        Assert.Empty(differences);
    }

    [Theory]
    [InlineData("side.resolve")]
    [InlineData("cash.toPerspective")]
    [InlineData("party.resolveLei")]
    [InlineData("party.resolveAlias")]
    public void The_registry_builds_a_rule_that_is_not_obsolete_for_every_trading_rule_that_reads_a_name(string ruleId)
    {
        var rule = ruleId switch
        {
            "side.resolve" => Registered(ruleId, CultureInfo.InvariantCulture, ("code", "Code"), ("quantity", "Qty")),
            "cash.toPerspective" => Registered(ruleId, CultureInfo.InvariantCulture, ("to", "NetCash"), ("perspective", "Persp"), ("invertWhen", "DEALER")),
            _ => Registered(ruleId, CultureInfo.InvariantCulture, ("from", "Name"), ("to", "Counterparty")),
        };

        Assert.False(Attribute.IsDefined(rule.GetType(), typeof(ObsoleteAttribute)));
        Assert.Equal(ruleId, rule.RuleId);
    }
}
