using System.Collections.Immutable;
using System.Globalization;
using RecDiffy.Results;

namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record SheetPage(IReadOnlyList<SheetRow> Rows, int FrozenRows);
