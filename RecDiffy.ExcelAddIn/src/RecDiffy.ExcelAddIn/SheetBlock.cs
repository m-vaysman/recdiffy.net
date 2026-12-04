using RecDiffy.ExcelAddIn.ViewModels;

namespace RecDiffy.ExcelAddIn;

public sealed record SheetBlock(int Page, int FirstRow, IReadOnlyList<SheetRow> Rows, int ResultsAfter)
{
    public int Width => Math.Max(1, Rows.Max(row => row.Cells.Count));
}
