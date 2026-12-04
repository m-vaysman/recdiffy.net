namespace RecDiffy.ExcelAddIn.ViewModels;

public abstract record CsvPeek
{
    private CsvPeek()
    {
    }

    public sealed record Read(SourcePreview Preview) : CsvPeek;

    public sealed record Rejected(string Reason) : CsvPeek;
}
