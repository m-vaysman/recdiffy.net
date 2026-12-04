namespace RecDiffy;

public sealed record TraceStep(string RuleId, string Field, string? Raw, string? Canonical);
