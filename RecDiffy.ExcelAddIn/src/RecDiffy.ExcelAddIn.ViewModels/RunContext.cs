using System.Globalization;
using RecDiffy.Results;

namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record RunContext(IReconciliationResult Result, SideRows Left, SideRows Right, IReadOnlyList<string> KeyFields);
