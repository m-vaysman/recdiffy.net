using RecDiffy.ExcelAddIn.ViewModels;

namespace RecDiffy.ExcelAddIn.ViewModels.Tests;

internal sealed class RecordingLog : IAddInLog
{
    public List<Logged> Entries { get; } = [];

    public void Write(LogSeverity severity, string area, string message) => Entries.Add(new Logged(severity, area, message));
}
