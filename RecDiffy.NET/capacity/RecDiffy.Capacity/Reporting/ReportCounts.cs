using RecDiffy.Results;

namespace RecDiffy.Capacity;

internal sealed record ReportCounts(
    int Matched,
    int Exact,
    int WithinTolerance,
    int Break,
    int LeftOnly,
    int RightOnly,
    int Ambiguous,
    int SearchIncomplete,
    int Quarantined,
    int Suppressed)
{
    public static ReportCounts Zero { get; } = new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    public static ReportCounts From(RunSummary summary) => new(
        summary.Matched,
        summary.Exact,
        summary.WithinTolerance,
        summary.Break,
        summary.LeftOnly,
        summary.RightOnly,
        summary.Ambiguous,
        summary.SearchIncomplete,
        summary.Quarantined,
        summary.Suppressed);

    public static ReportCounts Expected(ExpectedOutcome expected) => new(
        expected.Matched,
        expected.Exact,
        0,
        expected.Break,
        expected.LeftOnly,
        expected.RightOnly,
        0,
        0,
        0,
        0);

    public string Describe() =>
        $"matched {Matched.ToInvariant()}, exact {Exact.ToInvariant()}, within tolerance {WithinTolerance.ToInvariant()}, "
        + $"break {Break.ToInvariant()}, left only {LeftOnly.ToInvariant()}, right only {RightOnly.ToInvariant()}, "
        + $"ambiguous {Ambiguous.ToInvariant()}, search incomplete {SearchIncomplete.ToInvariant()}, "
        + $"quarantined {Quarantined.ToInvariant()}, suppressed {Suppressed.ToInvariant()}";
}
