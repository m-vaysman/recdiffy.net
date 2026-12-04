using RecDiffy.Results;

namespace RecDiffy.Capacity;

internal sealed record CapacityReport(
    int SchemaVersion,
    ReportRun Run,
    ReportSource Source,
    ReportHost Host,
    IReadOnlyList<ReportCase> Cases,
    ReportDerived Derived,
    ReportConcurrency? Concurrency,
    IReadOnlyList<string> Notes);
