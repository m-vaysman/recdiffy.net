namespace RecDiffy.ExcelAddIn.ViewModels;

public abstract record RangeChoice
{
    private RangeChoice()
    {
    }

    public sealed record Picked(ExcelRangePick Range) : RangeChoice;

    public sealed record Canceled : RangeChoice;

    public sealed record Rejected(string Reason) : RangeChoice;
}
