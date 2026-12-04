using RecDiffy.Results;

namespace RecDiffy.Capacity;

internal sealed record ReportRun(
    string Id,
    string HarnessVersion,
    string EngineVersion,
    string ProfileId,
    string ProfileVersion,
    string ProfileHash,
    int Seed,
    int Repeats,
    string Sweep,
    IReadOnlyList<int> Sizes,
    string CommandLine,
    string StartedAtUtc,
    string FinishedAtUtc,
    double DurationSeconds,
    double CompileSeconds);
