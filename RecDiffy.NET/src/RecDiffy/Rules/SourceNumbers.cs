using System.Globalization;

namespace RecDiffy.Rules;

// The one reader of a number a rule takes from the source: decimal.parse, decimal.scale and quantity.absolute read a cell with it.
internal static class SourceNumbers
{
    // A float or double is never converted: any conversion is a choice the user has to make before the value arrives.
    public static SourceNumberRead Read(object? raw, NumberFormatInfo format) =>
        raw switch
        {
            double or float or Half => SourceNumberRead.Refused("FloatValue"),
            _ => raw.ReadNumber(format).Convert(
                static number => SourceNumberRead.Of(number),
                static () => SourceNumberRead.Blank,
                static () => SourceNumberRead.Refused("DecimalParse")),
        };

    // What one argument of a rule names, as the compiled read contract decided it for this side. Null in format version 1, where
    // a rule reads a name as it always has. A name the contract does not resolve stands for the source column: the compiler
    // refuses that profile, so the answer only has to be total.
    public static ReadSource? ReadOf(RuleSettings settings, string name, FieldSchema schema)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(schema);
        return settings.Columns is null
            ? null
            : settings.Read(ReadTarget.ColumnElseField, name, schema)?.Source ?? ReadSource.Column;
    }
}
