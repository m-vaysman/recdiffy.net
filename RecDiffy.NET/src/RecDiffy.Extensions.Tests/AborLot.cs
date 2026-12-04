namespace RecDiffy.Extensions.Tests;

public sealed record AborLot(string Fund, string Isin, string LotId, int Qty, decimal Price)
{
    public decimal MarketValue => Qty * Price;
}
