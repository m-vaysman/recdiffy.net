namespace RecDiffy.Results;

/// <summary>The counts a reader can check against what it received: the entries, and each side's rows by what became of them.</summary>
/// <param name="Entries">The number of <see cref="IReconciliationResult.Entries"/>.</param>
/// <param name="Left">The left side's rows.</param>
/// <param name="Right">The right side's rows.</param>
public sealed record RunCounts(int Entries, SideCounts Left, SideCounts Right);
