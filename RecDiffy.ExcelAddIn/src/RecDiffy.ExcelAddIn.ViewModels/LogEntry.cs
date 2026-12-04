namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record LogEntry(DateTimeOffset At, LogSeverity Severity, string Area, string Message);
