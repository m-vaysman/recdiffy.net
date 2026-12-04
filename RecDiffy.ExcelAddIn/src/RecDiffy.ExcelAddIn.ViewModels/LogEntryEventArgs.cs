namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed class LogEntryEventArgs(LogEntry entry) : EventArgs
{
    public LogEntry Entry { get; } = entry ?? throw new ArgumentNullException(nameof(entry));
}
