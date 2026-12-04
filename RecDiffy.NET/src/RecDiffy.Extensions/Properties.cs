using System.Data;
using System.Globalization;
using System.Reflection;
using RecDiffy.Results;

namespace RecDiffy.Extensions;

internal static class Properties
{
    public static PropertyInfo[] Of<T>() =>
        [.. typeof(T)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.CanRead && property.GetIndexParameters().Length == 0)];

    public static Type ColumnType(PropertyInfo property) =>
        Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;

    public static object Value<T>(PropertyInfo property, IReadOnlyList<T> items, int index) =>
        index < items.Count && property.GetValue(items[index]) is { } value ? value : DBNull.Value;
}
