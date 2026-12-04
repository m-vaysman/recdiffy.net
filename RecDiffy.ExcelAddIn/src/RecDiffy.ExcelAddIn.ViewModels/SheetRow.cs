using System.Collections.Immutable;
using System.Globalization;
using RecDiffy.Results;

namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record SheetRow(SheetRowKind Kind, IReadOnlyList<SheetValue> Cells)
{
    public static SheetRow Blank { get; } = new(SheetRowKind.Plain, []);
}
