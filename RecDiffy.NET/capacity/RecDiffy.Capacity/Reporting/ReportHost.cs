using RecDiffy.Results;

namespace RecDiffy.Capacity;

internal sealed record ReportHost(
    string Machine,
    string Os,
    string Architecture,
    int LogicalProcessors,
    string Runtime,
    string Sdk,
    string GcMode,
    string GcLatencyMode,
    long GcHeapLimitBytes,
    bool Aot,
    bool DynamicCode);
