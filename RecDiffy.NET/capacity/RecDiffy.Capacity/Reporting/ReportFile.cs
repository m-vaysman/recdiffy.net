using RecDiffy.Results;

namespace RecDiffy.Capacity;

internal sealed record ReportFile(string Kind, string Path, long Bytes, string? SkipReason);
