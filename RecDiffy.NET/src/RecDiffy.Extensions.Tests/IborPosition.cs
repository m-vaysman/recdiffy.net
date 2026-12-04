namespace RecDiffy.Extensions.Tests;

public sealed record IborPosition(string Fund, string Ticker, string Isin, int Qty, decimal Price)
{
    public decimal MarketValue => Qty * Price;
}
