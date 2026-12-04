namespace RecDiffy;

public sealed record Diagnostic(string Code, DiagnosticSeverity Severity, string RuleId, string? Field, string? RawText);
