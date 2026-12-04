using System.Globalization;

namespace RecDiffy;

// A condition or route operand written as a JSON number in a profile of format version 2. 100, 100.0 and 100.00 are one
// number, so each is held and written with no trailing zeros: the same plan, the same hash, and the same text on a round trip.
internal static class OperandNumbers
{
    public static string Text(decimal number) =>
        number == 0m ? "0" : number.ToString("G29", CultureInfo.InvariantCulture);

    public static decimal Normalized(decimal number) =>
        decimal.Parse(Text(number), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
}
