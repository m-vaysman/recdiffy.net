using System.Collections.Immutable;

namespace RecDiffy.Excel.Reports;

internal sealed record ReportInfo(
    ReportKind Kind,
    string Id,
    string Name,
    string Title,
    string Office,
    string Users,
    string Question,
    string Cadence,
    string About)
{
    public string Tab => $"{Id}_{Name}";
}
