using System.Globalization;

namespace RecDiffy.Rules;

internal enum SourceReadKind
{
    Value,
    Blank,
    Refused,
}

// What one source cell states as a number. A refused read carries the diagnostic code that names why; the others carry none.
internal readonly record struct SourceNumberRead(SourceReadKind Kind, decimal Number, string Code)
{
    public static SourceNumberRead Of(decimal number) => new(SourceReadKind.Value, number, string.Empty);

    public static SourceNumberRead Blank { get; } = new(SourceReadKind.Blank, 0m, string.Empty);

    public static SourceNumberRead Refused(string code) => new(SourceReadKind.Refused, 0m, code);
}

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

// The field a source number is written to, and the one step every rule that reads a source number applies to it: fit the
// exact result of the rule's declared conversion to the field's scale. A number with a non-zero digit beyond the scale is
// refused when the profile asks for it, which format version 2 does, with the diagnostic decimal.parse has always given. In
// format version 1 the step rounds with the profile's midpoint, as every such rule did.
internal sealed class SourceNumberTarget(string ruleId, string to, int scale, MidpointMode midpoint, bool refuseBeyondScale)
{
    public const string BeyondScale = "DecimalBeyondScale";

    public string To => to;

    // Null when the number is refused. Rounding to the scale changes a number exactly when a non-zero digit lies beyond it,
    // whatever the midpoint, so what is accepted has lost nothing.
    public decimal? Fit(decimal exact) =>
        refuseBeyondScale && decimal.Round(exact, scale, MidpointRounding.ToEven) != exact
            ? null
            : Rounding.Round(exact, scale, midpoint);

    public RowContext Write(RowContext row, decimal exact, string? rawText) =>
        Fit(exact) switch
        {
            { } fitted => row.Write(to, CanonicalCell.FromDecimal(fitted), ruleId, rawText, fitted.ToString(CultureInfo.InvariantCulture)),
            null => Reject(row, BeyondScale, rawText),
        };

    public RowContext Reject(RowContext row, string code, string? rawText) =>
        row.Write(to, CanonicalCell.Null(FieldType.Decimal), ruleId, rawText, null)
            .Diagnose(code, DiagnosticSeverity.Invalid, ruleId, to, rawText);

    public RowContext Blank(RowContext row, string? rawText) =>
        row.Write(to, CanonicalCell.Null(FieldType.Decimal), ruleId, rawText, null);

    // The field the rule reads holds no number. It is unknown for the reason it is unknown, so a blank stays a blank and an
    // unreadable value stays unreadable, and the rule does not diagnose again what the rule that wrote the field diagnosed.
    public RowContext Unestablished(RowContext row, string field, string code) =>
        row.EmptyReasonOf(field) switch
        {
            EmptyReason.NotEmpty => Reject(row, code, row.Display(field)),
            var reason => row.Write(to, CanonicalCell.Null(FieldType.Decimal, reason), ruleId, null, null),
        };
}
