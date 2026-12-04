using RecDiffy.Results;

namespace RecDiffy.Capacity;

internal sealed record ReportSample(
    double EngineSeconds,
    double ExcelSeconds,
    double TotalSeconds,
    long PeakManagedHeapBytes,
    long PeakWorkingSetBytes,
    long AllocatedBytes,
    double GcPauseSeconds,
    int Gen0,
    int Gen1,
    int Gen2);
