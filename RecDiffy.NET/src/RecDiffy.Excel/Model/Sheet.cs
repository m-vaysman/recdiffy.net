using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace RecDiffy.Excel.Model;

internal sealed record Sheet(
    string Name,
    ImmutableSortedDictionary<CellAddress, Cell> Cells,
    ImmutableList<CellRange> Merges,
    ImmutableSortedDictionary<int, double> ColumnWidths,
    ImmutableSortedDictionary<int, double> RowHeights,
    ImmutableSortedDictionary<int, int> RowOutline,
    CellAddress? Freeze,
    CellRange? AutoFilter,
    ImmutableList<ConditionalRule> Rules,
    ImmutableList<BarChart> Charts,
    bool ShowGridLines,
    bool SummaryBelow)
{
    public static Sheet Empty(string name) => new(
        name,
        ImmutableSortedDictionary.Create<CellAddress, Cell>(AddressOrder.Instance),
        [],
        ImmutableSortedDictionary<int, double>.Empty,
        ImmutableSortedDictionary<int, double>.Empty,
        ImmutableSortedDictionary<int, int>.Empty,
        null,
        null,
        [],
        [],
        false,
        true);
}
