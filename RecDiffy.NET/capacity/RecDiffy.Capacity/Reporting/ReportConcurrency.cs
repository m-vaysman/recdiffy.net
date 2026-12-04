using RecDiffy.Results;

namespace RecDiffy.Capacity;

internal sealed record ReportConcurrency(
    int RowsPerRun,
    int Repeats,
    string GcMode,
    int LogicalProcessors,
    string BaselineFingerprint,
    bool AllMatchBaseline,
    IReadOnlyList<ReportConcurrencyCase> Cases,
    IReadOnlyList<string> Notes);
