using System.Diagnostics;
using RecDiffy.Results;

namespace RecDiffy.Capacity;

internal sealed record ConcurrencyOutcome(
    IReadOnlyList<ReportConcurrencyCase> Cases,
    bool AllMatchBaseline,
    string BaselineFingerprint);
