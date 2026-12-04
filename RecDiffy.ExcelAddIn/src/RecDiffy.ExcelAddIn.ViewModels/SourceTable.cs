namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record SourceTable(IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<object?>> Rows)
{
    public IReadOnlyList<int> SheetRows { get; init; } = [];

    public bool Uses1904 { get; init; }
}
