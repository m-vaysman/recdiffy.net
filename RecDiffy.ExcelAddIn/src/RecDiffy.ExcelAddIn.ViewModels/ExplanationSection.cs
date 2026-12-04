using System.Globalization;
using RecDiffy.Results;

namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record ExplanationSection(string Title, IReadOnlyList<string> Lines);
