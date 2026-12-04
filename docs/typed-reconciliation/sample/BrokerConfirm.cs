using System.Data;
using System.Globalization;
using RecDiffy;
using Sylvan.Data.Csv;
using Sylvan.Data.Excel;

// What the broker says we traded. One CSV line per confirmation.
public sealed record BrokerConfirm(
    string ConfirmId, string? TradeRef, DateOnly TradeDate, string Isin, string Side,
    decimal Quantity, decimal Price, decimal NetAmount);
