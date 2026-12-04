using System.Collections.Immutable;
using RecDiffy.Excel.Model;

namespace RecDiffy.Excel.Reports;

/// <summary>A column of a data tab. The value function receives the item and the sheet row it lands on.</summary>
internal sealed record DataColumn<T>(string Key, Func<T, int, object?> Value, string? Format = null, double Width = 12, Func<T, string?>? FormatFor = null)
{
    public static DataColumn<T> Of(string key, Func<T, object?> value, string? format = null, double width = 12) =>
        new(key, (item, _) => value(item), format, width);

    public string? FormatOf(T item) => FormatFor?.Invoke(item) ?? Format;
}
