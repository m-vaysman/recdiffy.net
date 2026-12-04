namespace RecDiffy.ExcelAddIn.ViewModels;

public abstract record SourceRead
{
    private SourceRead()
    {
    }

    public sealed record Read(ExcelRangePick Range, SourceTable Table, SourcePreview Preview) : SourceRead;

    public sealed record Rejected(string Reason) : SourceRead;
}
