using System.Collections.Immutable;
using System.Globalization;
using RecDiffy.Results;

namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record ResultSheet(
    string Name,
    IReadOnlyList<SheetPage> Pages,
    int Results,
    SheetCell StatusCell,
    string FinalStatus,
    bool IsStale);
