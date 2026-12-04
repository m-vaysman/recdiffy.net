using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

// Replaced by AbsoluteQuantityRule (#147). This reader takes only decimal and text, so an int or long quantity
// becomes a null with no diagnostic, and so does unreadable text. Kept unchanged and unregistered; delete when agreed.
[Obsolete("Replaced by AbsoluteQuantityRule: drops int and long raw quantities and writes a silent null for unreadable text. See #147.")]
internal static class QuantityAbsolute
{
    public static RowContext Apply(RowContext row, string from, string to, string ruleId)
    {
        var raw = row.Raw.TryGetValue(from, out var value) ? value : null;
        var number = raw switch
        {
            decimal dec => dec,
            string text when decimal.TryParse(text, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var parsed) => parsed,
            _ when row.Values.TryGetValue(from, out var cell) && !cell.IsNull => cell.Number,
            _ => (decimal?)null,
        };
        return number is { } quantity
            ? row.Write(to, CanonicalCell.FromDecimal(decimal.Abs(quantity)), ruleId, raw?.ToString(), decimal.Abs(quantity).ToString(System.Globalization.CultureInfo.InvariantCulture))
            : row.Write(to, CanonicalCell.Null(FieldType.Decimal), ruleId, raw?.ToString(), null);
    }
}
