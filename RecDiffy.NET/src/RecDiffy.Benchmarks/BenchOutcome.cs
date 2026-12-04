using System.Globalization;

namespace RecDiffy.Benchmarks;

// Matches counts committed groups. Every other field counts rows.
public sealed record BenchOutcome(int Matches, int MatchedRows, int AmbiguousRows, int BlockedRows, int ExhaustedRows, int LeftOnlyRows, int RightOnlyRows)
{
    public static BenchOutcome Empty { get; } = new(0, 0, 0, 0, 0, 0, 0);
}
