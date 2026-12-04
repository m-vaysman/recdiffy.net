using System.Globalization;

namespace RecDiffy.Benchmarks;

// Rows is half the total row count. Width is the number of targets that share one block.
public sealed record BenchDataset(BenchShape Shape, int Rows, int Width, IReadOnlyList<BenchTrade> Left, IReadOnlyList<BenchTrade> Right, BenchOutcome Expected);
