using System.Collections.Immutable;
using RecDiffy.Excel.Facts;
using RecDiffy.Excel.Model;
using RecDiffy.Results;

namespace RecDiffy.Excel.Reports;

internal sealed record SideBySideBlock(string Currency, string Measure, IReadOnlyList<SideBySideLine> Lines);
