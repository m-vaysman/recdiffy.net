using RecDiffy.ExcelAddIn.ViewModels;

namespace RecDiffy.ExcelAddIn.ViewModels.Tests;

internal static class LogEntries
{
    public static LogEntry At(int minute, LogSeverity severity, string message) =>
        new(StepClock.Now.AddMinutes(minute), severity, LogAreas.Run, message);
}
