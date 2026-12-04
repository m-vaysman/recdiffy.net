using System.Globalization;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace RecDiffy.IO.Tests.OracleMatrix;

// A sheet's rows as a record source, so tests can reorder rows or rename their IDs. Each column binds by what its
// cells hold: decimals as decimals, dates as dates, and anything mixed or textual as invariant text.
internal static class ObjectSources
{
    public static RecordSource From(string name, IReadOnlyList<IReadOnlyDictionary<string, object?>> rows) =>
        RecordSources.FromObjects(name, rows, rows.SelectMany(row => row.Keys).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)
            .Aggregate(new SourceMap<IReadOnlyDictionary<string, object?>>(), (map, column) => Bind(map, column, rows)));

    private static SourceMap<IReadOnlyDictionary<string, object?>> Bind(SourceMap<IReadOnlyDictionary<string, object?>> map, string column, IReadOnlyList<IReadOnlyDictionary<string, object?>> rows) =>
        rows.Select(row => row.GetValueOrDefault(column)?.GetType()).OfType<Type>().Distinct().ToArray() switch
        {
            [var type] when type == typeof(decimal) => map.Decimal(column, row => row.GetValueOrDefault(column) as decimal?),
            [var type] when type == typeof(DateOnly) => map.Date(column, row => row.GetValueOrDefault(column) as DateOnly?),
            _ => map.Text(column, row => SheetRows.Text(row.GetValueOrDefault(column))),
        };
}
