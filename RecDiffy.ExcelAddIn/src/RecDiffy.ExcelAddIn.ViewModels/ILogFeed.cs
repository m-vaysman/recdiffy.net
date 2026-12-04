namespace RecDiffy.ExcelAddIn.ViewModels;

public interface ILogFeed
{
    event EventHandler<LogEntryEventArgs>? Added;

    IReadOnlyList<LogEntry> Snapshot();
}
