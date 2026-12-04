using System.Collections.Immutable;
using System.Globalization;
using RecDiffy.Results;

namespace RecDiffy.ExcelAddIn.ViewModels;

public enum SheetRowKind
{
    Plain,
    Heading,
    Result,
    Problem,
}
