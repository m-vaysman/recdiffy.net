using System.Globalization;

namespace RecDiffy;

// A condition or route operand written as a JSON number in a profile of format version 2. 100, 100.0 and 100.00 are one
// number, so each is held and written with no trailing zeros: the same plan, the same hash, and the same text on a round trip.
internal static class OperandNumbers
{
    public static string Text(decimal number) => number.ToString(CultureInfo.InvariantCulture) switch
    {
        _ when number == 0m => "0",
        var plain when plain.Contains('.', StringComparison.Ordinal) => plain.TrimEnd('0').TrimEnd('.'),
        var plain => plain,
    };

    // The JSON reader rounds a number it cannot keep to a decimal and says nothing, so the digits the file wrote are compared with
    // the digits the decimal holds. Each is reduced to its sign, its significant digits and a power of ten.
    public static bool HoldsExactly(string written, decimal number) =>
        Reduce(written) is { } wrote && wrote == Reduce(number.ToString(CultureInfo.InvariantCulture));

    private readonly record struct Reduced(bool Negative, string Digits, long Exponent);

    private static Reduced? Reduce(string text)
    {
        var body = text.TrimStart('-', '+');
        var at = body.IndexOfAny(['e', 'E']);
        var mantissa = at < 0 ? body : body[..at];
        var power = 0L;
        if (at >= 0 && long.TryParse(body[(at + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out power) is false)
            return null;

        var point = mantissa.IndexOf('.', StringComparison.Ordinal);
        var places = point < 0 ? 0 : mantissa.Length - point - 1;
        var significant = mantissa.Replace(".", "", StringComparison.Ordinal).TrimStart('0');
        var digits = significant.TrimEnd('0');
        return digits.Length == 0
            ? new Reduced(false, "", 0)
            : new Reduced(text.StartsWith('-'), digits, power - places + (significant.Length - digits.Length));
    }

    public static decimal Normalized(decimal number) =>
        decimal.Parse(Text(number), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
}
