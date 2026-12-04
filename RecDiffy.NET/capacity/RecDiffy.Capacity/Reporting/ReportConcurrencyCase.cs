using RecDiffy.Results;

namespace RecDiffy.Capacity;

internal sealed record ReportConcurrencyCase(
    string Style,
    string Sharing,
    int Level,
    int Runs,
    int RowsPerRun,
    long TotalRows,
    double WallSeconds,
    double RunsPerMinute,
    double RowsPerSecond,
    double ScalingEfficiencyPercent,
    double CoresUsed,
    double CoresUsedPercent,
    long AllocatedBytes,
    double AllocatedBytesPerSecond,
    double GcPauseSeconds,
    int Gen0,
    int Gen1,
    int Gen2,
    long PeakManagedHeapBytes,
    long PeakWorkingSetBytes,
    int PeakThreadPoolThreads,
    int PeakPendingWorkItems,
    int PeakThreads,
    long LockContentionCount,
    double LatencyP50Seconds,
    double LatencyP95Seconds,
    double LatencyP99Seconds,
    bool ResultsMatchBaseline,
    string Fingerprint)
{
    public double ThroughputBarPercent { get; init; }
}
