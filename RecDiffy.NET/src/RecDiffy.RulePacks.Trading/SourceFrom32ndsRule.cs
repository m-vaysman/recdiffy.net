using System.Globalization;
using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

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
