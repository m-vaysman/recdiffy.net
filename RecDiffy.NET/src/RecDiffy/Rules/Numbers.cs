using System.Globalization;

namespace RecDiffy.Rules;

internal static class Numbers
{
    // A double that does not fit in decimal is Failed. It is not parsed again as text.
    public static NumberRead CanBeNumber(this object? raw) => raw switch
    {
        null or "" => NumberRead.Missing,
        decimal value => NumberRead.Of(value),
        int value => NumberRead.Of(value),
        long value => NumberRead.Of(value),
        double value when Rounding.TryFromDouble(value, out var number) => NumberRead.Of(number),
        float value when Rounding.TryFromDouble(value, out var number) => NumberRead.Of(number),
        string text when GroupsThousands(text) && decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed) => NumberRead.Of(parsed),
        _ => NumberRead.Failed,
    };

    // A comma is a thousands separator only in groups of three. "1,5" fails the parse instead of becoming 15.
    private static bool GroupsThousands(string text)
    {
        var groups = text.Split('.')[0].Trim().Trim('+', '-').Trim().Split(',');
        return groups is [_] || (groups[0].Length is >= 1 and <= 3 && groups.Skip(1).All(group => group.Length == 3));
    }
}
