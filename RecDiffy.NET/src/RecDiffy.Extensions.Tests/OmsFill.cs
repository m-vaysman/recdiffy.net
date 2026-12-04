namespace RecDiffy.Extensions.Tests;

public sealed record OmsFill(string ClOrdId, string ExecId, string Ticker, string Isin, DateOnly TradeDate, string Side, int Qty, decimal Price, decimal Fees)
{
    public decimal Cash => Side == "BUY" ? (Qty * Price) + Fees : (Qty * Price) - Fees;
}
