using RecDiffy.Results;

namespace RecDiffy.Capacity;

internal sealed record ReportCase(
    int Size,
    int LeftRows,
    int RightRows,
    int TotalRows,
    string Outcome,
    bool? KnownOutcomeMatches,
    string? FailureStage,
    double TimeToFailureSeconds,
    ReportCounts Expected,
    ReportCounts Actual,
    IReadOnlyList<ReportSample> Samples,
    double LatencySeconds,
    double LatencyP95Seconds,
    double LatencyP99Seconds,
    double ThroughputRowsPerSecond,
    double EndToEndRowsPerSecond,
    long PeakManagedHeapBytes,
    long PeakWorkingSetBytes,
    long AllocatedBytes,
    double GcPauseSeconds,
    long RetainedHeapBytes,
    double BytesPerInputRow,
    int RowsSearched,
    int RowsBlocked,
    int AggregateOverflowFields,
    IReadOnlyList<ReportStage> Stages,
    IReadOnlyList<ReportFile> Files,
    IReadOnlyList<string> Notes)
{
    public double WallTimeBarPercent { get; init; }

    public double PeakHeapBarPercent { get; init; }
}
