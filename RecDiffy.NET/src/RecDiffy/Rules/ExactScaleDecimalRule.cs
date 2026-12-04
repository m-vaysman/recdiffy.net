using System.Globalization;

namespace RecDiffy.Rules;

// Format version 2: decimal.parse that does not round a source value away. A number read from the source (text or a decimal)
// with a non-zero digit beyond the field's scale is refused as a bad number is: DecimalBeyondScale, Invalid, and an empty cell
// that reads as Unreadable. Rounding it would keep a value the source never said. Trailing zeros beyond the scale lose nothing:
// 33.330 at scale 2 is 33.33. Every other value, and every refusal decimal.parse already makes, is CultureDecimalRule's, which
// this rule holds and runs unchanged: version 1 builds CultureDecimalRule alone and never comes here.
// Replaced by SourceDecimalRule (product issue 73): it parses each number twice and only decimal.parse had it. Nothing selects it.
#pragma warning disable MA0182
[Obsolete("Replaced by SourceDecimalRule: wraps CultureDecimalRule and parses each number twice, and only decimal.parse refuses a digit beyond the scale. See product issue 73.")]
internal sealed class ExactScaleDecimalRule(string from, string to, int scale, MidpointMode midpoint, NumberFormatInfo format) : INormalizationRule
#pragma warning restore MA0182
{
    private readonly CultureDecimalRule _decimalParse = new(from, to, scale, midpoint, format);

    public string RuleId => _decimalParse.RuleId;

    public RulePhase Phase => _decimalParse.Phase;

    public IReadOnlyList<FieldId> Reads => _decimalParse.Reads;

    public IReadOnlyList<FieldId> Writes => _decimalParse.Writes;

    public void Apply(ref RowContext row)
    {
        if (Refused(row) is { } rawText)
            row = row.Write(to, CanonicalCell.Null(FieldType.Decimal), RuleId, rawText, null)
                .Diagnose("DecimalBeyondScale", DiagnosticSeverity.Invalid, RuleId, to, rawText);
        else
            _decimalParse.Apply(ref row);
    }

    // The source text of a number finer than the scale, or null. Only text and decimal are read here: any other source value is
    // CultureDecimalRule's to read or refuse. The accepted path allocates nothing: the source text is built only for a refusal.
    private string? Refused(RowContext row) =>
        row.Raw.TryGetValue(from, out var raw)
            && raw is string or decimal
            && raw.ReadNumber(format) is { Kind: NumberKind.Value } read
            && HasDigitsBeyond(read.Convert(static number => number, static () => 0m, static () => 0m), scale)
            ? InvariantText.Of(raw)
            : null;

    // Rounding to the scale changes the value exactly when a non-zero digit lies beyond it, whatever the midpoint.
    private static bool HasDigitsBeyond(decimal number, int scale) =>
        decimal.Round(number, scale, MidpointRounding.ToEven) != number;
}
