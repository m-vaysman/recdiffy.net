using System.Globalization;
using RecDiffy.Results;

namespace RecDiffy.ExcelAddIn.ViewModels;

public abstract record RunOutcome
{
    private RunOutcome()
    {
    }

    public sealed record Completed(IReconciliationResult Result, SideRows Left, SideRows Right, DateTimeOffset ReadAt) : RunOutcome;

    public sealed record Canceled : RunOutcome;

    public sealed record Failed(string Reason) : RunOutcome;
}
