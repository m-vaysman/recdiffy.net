using System.Diagnostics;
using RecDiffy.Results;

namespace RecDiffy.Capacity;

internal sealed record BatchResult(
    double WallSeconds,
    IReadOnlyList<double> LatencySeconds,
    IReadOnlyList<string> Fingerprints,
    long AllocatedBytes,
    double GcPauseSeconds,
    int Gen0,
    int Gen1,
    int Gen2,
    double CpuSeconds,
    long LockContentionCount,
    long PeakHeapBytes,
    long PeakWorkingSetBytes,
    int PeakThreadPoolThreads,
    int PeakPendingWorkItems,
    int PeakThreads)
{
    public bool Matches(string baseline) => Fingerprints.All(fingerprint => string.Equals(fingerprint, baseline, StringComparison.Ordinal));
}
