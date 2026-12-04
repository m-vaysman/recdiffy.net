using System.Globalization;
using RecDiffy.Results;

namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record SideRows(string Label, IReadOnlyList<int> SheetRows)
{
    public static SideRows Records(string label) => new(label, []);

    public string Describe(int ordinal) =>
        ordinal >= 0 && ordinal < SheetRows.Count
            ? string.Create(CultureInfo.CurrentCulture, $"row {SheetRows[ordinal]:N0}")
            : string.Create(CultureInfo.CurrentCulture, $"record {ordinal + 1:N0}");
}
