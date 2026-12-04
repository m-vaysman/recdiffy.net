using RecDiffy.Results;
using RecDiffy.Rules;

namespace RecDiffy.Tests;

public class DiffTests
{
    private static readonly FieldDeclaration[] Fields =
    [
        new("Counterparty", FieldType.Symbol, FieldRole.Key, 0),
        new("Instrument", FieldType.Symbol, FieldRole.Key, 0),
        new("TradeDate", FieldType.Date, FieldRole.Key, 0),
        new("Side", FieldType.Symbol, FieldRole.Key, 0),
        new("AssetClass", FieldType.Symbol, FieldRole.Key, 0),
        new("Quantity", FieldType.Decimal, FieldRole.Economic, 2),
        new("Price", FieldType.Decimal, FieldRole.Economic, 6),
        new("Accrued", FieldType.Decimal, FieldRole.Economic, 2),
        new("Fees", FieldType.Decimal, FieldRole.Economic, 2),
        new("NetCash", FieldType.Decimal, FieldRole.Economic, 2),
    ];

    [Fact]
    public void Keeps_an_accrued_delta_inside_an_inclusive_absolute_tolerance()
    {
        var diffs = FieldDiffer.Compare(
            Trade("L", Side.Left, 1m, 1m, 123_252.60m, 0m, 1m, "BUY", "Bond"),
            Trade("R", Side.Right, 1m, 1m, 123_251.58m, 0m, 1m, "BUY", "Bond"),
            Plan());

        var accrued = Assert.Single(diffs, diff => diff.Field.Name == "Accrued");
        Assert.Equal(FieldOutcome.WithinTolerance, accrued.Outcome);
        Assert.Equal(-1.02m, accrued.Delta.Number);
    }

    [Fact]
    public void Attributes_a_partial_fill_to_quantity()
    {
        var diffs = FieldDiffer.Compare(
            Trade("L", Side.Left, 100m, 2m, 50m, 10m, 240m, "SELL", "Equity"),
            Trade("R", Side.Right, 80m, 2m, 40m, 8m, 192m, "SELL", "Equity"),
            Plan());

        Assert.Equal(FieldOutcome.Break, diffs.Single(diff => diff.Field.Name == "Quantity").Outcome);
        Assert.Equal("Quantity", Assert.Single(diffs.Single(diff => diff.Field.Name == "Fees").AttributedTo));
        Assert.Contains("Quantity", diffs.Single(diff => diff.Field.Name == "NetCash").AttributedTo, StringComparer.Ordinal);
    }

    [Fact]
    public void Attributes_an_fx_cash_delta_to_the_rate()
    {
        var diffs = FieldDiffer.Compare(
            Trade("L", Side.Left, 1_000_000m, 1.2705m, 0m, 0m, 1_270_500m, "BUY", "Forward"),
            Trade("R", Side.Right, 1_000_000m, 1.2706m, 0m, 0m, 1_270_600m, "BUY", "Forward"),
            Plan());

        Assert.Equal(FieldOutcome.WithinTolerance, diffs.Single(diff => diff.Field.Name == "Price").Outcome);
        Assert.Equal(0.0001m, diffs.Single(diff => diff.Field.Name == "Price").Delta.Number);
        var cash = diffs.Single(diff => diff.Field.Name == "NetCash");
        Assert.Equal(FieldOutcome.WithinTolerance, cash.Outcome);
        Assert.Equal(100m, cash.Delta.Number);
        Assert.Equal("Price", Assert.Single(cash.AttributedTo));
    }

    private static DiffPlan Plan() => DiffPlan.From(
        new PathDeclaration("trade", new RouteDeclaration("route.all", null, null), [], new DiffDeclaration(new Dictionary<string, FieldDiffDeclaration>(StringComparer.Ordinal)
        {
            ["Accrued"] = new(new ToleranceDeclaration("Absolute", 1.25m, null, "trading.proRataToQuantity", null), "trading.proRataToQuantity", new WhenClause("AssetClass", null, null, ["Bond", "Swap"])),
            ["Fees"] = new(new ToleranceDeclaration("Absolute", 0.05m, null, "trading.proRataToQuantity", null), "trading.proRataToQuantity", null),
            ["Price"] = new(new ToleranceDeclaration("Absolute", 0.0001m, null, null, new WhenClause("AssetClass", "Forward", null, null)), null, null),
            ["NetCash"] = new(new ToleranceDeclaration("Attributed", null, null, "trading.netCash", null), "trading.netCash", null),
        })),
        Fields,
        MidpointMode.ToEven,
        RulePacks.Trading.TradingRulePack.AddTo(RuleRegistry.CreateCore()).Attributions);

    private static RowContext Trade(string id, Side side, decimal quantity, decimal price, decimal accrued, decimal fees, decimal cash, string direction, string asset)
    {
        var row = RowContext.Create(id, side, new Dictionary<string, object?>(StringComparer.Ordinal));
        row = Symbol(row, "Counterparty", "CITI");
        row = Symbol(row, "Instrument", "US1");
        row = Symbol(row, "Side", direction);
        row = Symbol(row, "AssetClass", asset);
        row = row.Write("TradeDate", CanonicalCell.FromDate(new DateOnly(2025, 6, 12)), "test", null, null);
        row = row.Write("Quantity", CanonicalCell.FromDecimal(quantity), "test", null, null);
        row = row.Write("Price", CanonicalCell.FromDecimal(price), "test", null, null);
        row = row.Write("Accrued", CanonicalCell.FromDecimal(accrued), "test", null, null);
        row = row.Write("Fees", CanonicalCell.FromDecimal(fees), "test", null, null);
        return row.Write("NetCash", CanonicalCell.FromDecimal(cash), "test", null, null);
    }

    private static RowContext Symbol(RowContext row, string field, string value)
    {
        var (pool, interned) = row.Pool.InternSymbol(value);
        return row.WithPool(pool).Write(field, CanonicalCell.FromInterned(FieldType.Symbol, interned), "test", null, value);
    }
}
