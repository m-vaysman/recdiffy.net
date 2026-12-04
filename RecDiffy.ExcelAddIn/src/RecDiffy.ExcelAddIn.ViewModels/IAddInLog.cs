namespace RecDiffy.ExcelAddIn.ViewModels;

public interface IAddInLog
{
    void Write(LogSeverity severity, string area, string message);
}
