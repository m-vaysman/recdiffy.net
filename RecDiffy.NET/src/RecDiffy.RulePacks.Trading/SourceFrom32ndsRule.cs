using System.Globalization;
using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

// price.from32nds. Reads a price written in 32nds, such as 99-01 or 99-01+, as the exact number it states (a plus sign adds half
// a 32nd), and fits it to the field's scale with SourceNumberTarget (product issue 73): rounded in format version 1, refused when a non-zero
// digit lies beyond the scale in format version 2. 99-01 is 99.03125, so it needs a field of five decimals, and 99-01+ six.
// What the rule reads is decided when the profile compiles. A format version 2 profile reads a listed source column from the
// source and nothing else, and a name that is only a field as that field. Format version 1 keeps its reading: the field, and
// the source column when the field holds nothing.
internal sealed class SourceFrom32ndsRule(string from, ReadSource? read, SourceNumberTarget target) : INormalizationRule
{
    public string RuleId => "price.from32nds";

    public RulePhase Phase => RulePhase.Parse;

    public IReadOnlyList<FieldId> Reads { get; } = [];

    public IReadOnlyList<FieldId> Writes => [new(target.To)];

    public static SourceFrom32ndsRule Create(RuleCall call, FieldSchema schema, RuleSettings settings)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(settings);
        var from = call.Strings["from"];
        var to = call.Strings["to"];
        return new SourceFrom32ndsRule(
            from,
            SourceNumbers.ReadOf(settings, from, schema),
            new SourceNumberTarget("price.from32nds", to, schema.Scale(to), settings.Midpoint, settings.RefuseBeyondScale));
    }

    public void Apply(ref RowContext row) =>
        row = read switch
        {
            null => Priced(row, row.Display(from) ?? ColumnText(row)),
            ReadSource.Column => Priced(row, ColumnText(row)),
            _ => row.Display(from) is { } text ? Priced(row, text) : target.Unestablished(row, from, "PriceParse"),
        };

    private string? ColumnText(RowContext row) =>
        row.Raw.TryGetValue(from, out var raw) && InvariantText.Of(raw)?.Trim() is { Length: > 0 } text ? text : null;

    private RowContext Priced(RowContext row, string? text) =>
        Parse(text) switch
        {
            null when text is null => target.Blank(row, null),
            { } price => target.Write(row, price, text),
            _ => target.Reject(row, "PriceParse", text),
        };

    // The whole part, a dash and two digits of 32nds, and an optional plus. Every step is exact: 1/32 and 1/64 are finite in decimal.
    private static decimal? Parse(string? text)
    {
        if (text is not { Length: > 2 })
            return null;
        var plus = text[^1] is '+';
        var body = plus ? text[..^1] : text;
        var dash = body.IndexOf('-', StringComparison.Ordinal);
        return dash is > 0 && body[(dash + 1)..] is { Length: 2 } ticksText
            && int.TryParse(body[..dash], NumberStyles.None, CultureInfo.InvariantCulture, out var whole)
            && int.TryParse(ticksText, NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
            && ticks is >= 0 and <= 31
                ? whole + (ticks / 32m) + (plus ? 1m / 64m : 0m)
                : null;
    }
}
