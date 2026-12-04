using RecDiffy.Results;

namespace RecDiffy.Capacity;

internal sealed record ReportFailure(int Size, string Outcome, string? Stage, double Seconds);
