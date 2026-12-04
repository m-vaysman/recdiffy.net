using System.Globalization;

namespace RecDiffy.Rules;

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
