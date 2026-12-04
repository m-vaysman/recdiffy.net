using System.Globalization;

namespace RecDiffy.Benchmarks;

// Scheme and Reference are the TradeRef identifier. Both are null when the row has none.
public sealed record BenchTrade(string Id, Side Side, string Instrument, decimal Quantity, decimal Price, decimal NetCash, string? Scheme, string? Reference);
