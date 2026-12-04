using RecDiffy.ExcelAddIn.ViewModels;

namespace RecDiffy.ExcelAddIn.ViewModels.Tests;

internal sealed class FakeFeed(params LogEntry[] snapshot) : ILogFeed
{
    public event EventHandler<LogEntryEventArgs>? Added;

    public bool HasListeners => Added is not null;

    public IReadOnlyList<LogEntry> Snapshot() => snapshot;

    public void Raise(LogEntry entry) => Added?.Invoke(this, new LogEntryEventArgs(entry));
}
