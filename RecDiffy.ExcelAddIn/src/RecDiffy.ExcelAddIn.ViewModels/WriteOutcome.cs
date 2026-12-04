using System.Globalization;

namespace RecDiffy.ExcelAddIn.ViewModels;

public abstract record WriteOutcome
{
    private WriteOutcome()
    {
    }

    public sealed record Completed(string Workbook, IReadOnlyList<string> Sheets, int Results) : WriteOutcome;

    public sealed record Canceled(string Workbook, IReadOnlyList<string> Sheets, int Written, int Total) : WriteOutcome;

    public sealed record Failed(string Reason, int Written, int Total) : WriteOutcome;
}
