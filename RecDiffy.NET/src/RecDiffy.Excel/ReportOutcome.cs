namespace RecDiffy.Excel;

/// <summary>What happened to one report: the file written, or why it was skipped.</summary>
public sealed record ReportOutcome(ReportKind Kind, string FileName, string? Path, string? SkipReason)
{
    public bool Written => SkipReason is null;
}
