using System.Collections.Immutable;
using RecDiffy.Excel.Facts;
using RecDiffy.Excel.Model;

namespace RecDiffy.Excel.Reports;

internal sealed record ReportDefinition(
    ReportKind Kind,
    ImmutableArray<ReportRole> Required,
    Func<ReportContext, string?> Unavailable,
    Func<ReportContext, ReportBody> Build)
{
    public ReportInfo Info => ReportCatalogue.Of(Kind);
}
