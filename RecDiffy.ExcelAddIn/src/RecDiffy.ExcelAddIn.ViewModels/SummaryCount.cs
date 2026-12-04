using System.Globalization;
using RecDiffy.Results;

namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record SummaryCount(string Label, int Count, bool NeedsAttention);
