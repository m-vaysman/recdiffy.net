using System.Collections.Immutable;
using RecDiffy.Excel.Facts;
using RecDiffy.Excel.Model;

namespace RecDiffy.Excel.Reports;

internal sealed record ReportBody(Sheet Sheet, ImmutableArray<DataTab> DataTabs);
