using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace RecDiffy.Excel.Model;

internal static class Address
{
    public static string Column(int column) => column switch
    {
        <= 0 => throw new ArgumentOutOfRangeException(nameof(column)),
        <= 26 => ((char)('A' + column - 1)).ToString(),
        _ => Column((column - 1) / 26) + (char)('A' + ((column - 1) % 26)),
    };

    public static string Cell(int row, int column) => $"{Column(column)}{row.ToInvariant()}";

    public static string Absolute(int row, int column) => $"${Column(column)}${row.ToInvariant()}";

    public static string Sheet(string sheet) =>
        sheet.All(character => char.IsLetterOrDigit(character) || character is '_') ? sheet : $"'{sheet.Replace("'", "''", StringComparison.Ordinal)}'";
}
