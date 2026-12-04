using System.Globalization;

namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record PreviewTable(IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<string>> Rows);
