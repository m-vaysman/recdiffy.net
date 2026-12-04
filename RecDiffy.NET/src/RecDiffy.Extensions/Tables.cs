using System.Data;
using System.Globalization;
using System.Reflection;
using RecDiffy.Results;

namespace RecDiffy.Extensions;

internal static class Tables
{
    public static DataTable Build(string tableName, IEnumerable<(string Name, Type Type)> columns, IEnumerable<object?[]> rows)
    {
        var table = new DataTable(tableName) { Locale = CultureInfo.InvariantCulture };
        table.Columns.AddRange([.. columns.Select(column => new DataColumn(column.Name, column.Type))]);
        foreach (var row in rows)
            table.Rows.Add(row);
        return table;
    }
}
