using RecDiffy.Results;

namespace RecDiffy.Capacity;

internal sealed record ReportDerived(
    int? LargestCompletedSize,
    ReportFailure? FirstFailure,
    IReadOnlyList<ReportScaling> Scaling,
    IReadOnlyList<ReportUnmeasuredStage> UnmeasuredStages);
