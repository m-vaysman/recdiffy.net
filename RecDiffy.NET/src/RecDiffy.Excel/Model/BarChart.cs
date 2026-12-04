using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace RecDiffy.Excel.Model;

internal sealed record BarChart(
    string Title,
    CellAddress Anchor,
    double WidthCm,
    double HeightCm,
    string CategoriesReference,
    IReadOnlyList<ChartSeries> Series,
    string? ValueAxisTitle,
    bool ReverseCategories);
