using System.Collections.Immutable;
using System.Globalization;
using RecDiffy.Results;

namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record ResultSheetOptions(bool IncludeExactMatches, bool IsStale, int RowLimit = ResultSheets.ExcelRowLimit);
