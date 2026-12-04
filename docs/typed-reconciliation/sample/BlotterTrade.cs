using System.Data;
using System.Globalization;
using RecDiffy;
using Sylvan.Data.Csv;
using Sylvan.Data.Excel;

// What our order management system booked. One Excel row per trade.
public sealed record BlotterTrade(
    string TradeId, DateTime ExecutedOn, string Isin, string BuySell,
    long Qty, decimal AvgPrice, decimal NetConsideration);
