using System.Globalization;

namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record ShownRun(RunOutcome.Completed Run, IReadOnlyList<string> KeyFields);
