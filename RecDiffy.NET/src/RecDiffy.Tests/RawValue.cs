using System.Globalization;
using RecDiffy.Rules;

namespace RecDiffy.Tests;

internal static class RawValue
{
    public static object? Of(string kind, string text) => kind switch
    {
        "null" => null,
        "text" => text,
        "decimal" => Number(text),
        "int" => int.Parse(text, CultureInfo.InvariantCulture),
        "long" => long.Parse(text, CultureInfo.InvariantCulture),
        "double" => double.Parse(text, CultureInfo.InvariantCulture),
        "float" => float.Parse(text, CultureInfo.InvariantCulture),
        "bool" => bool.Parse(text),
        "date" => DateOnly.Parse(text, CultureInfo.InvariantCulture),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown raw value kind."),
    };

    public static decimal Number(string text) => decimal.Parse(text, NumberStyles.Number, CultureInfo.InvariantCulture);
}
