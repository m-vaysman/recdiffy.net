using System.Globalization;
using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

// quantity.absolute. Writes the absolute value of a quantity, fitted to the field's scale with SourceNumberTarget (product issue 73): rounded
// in format version 1, refused when a non-zero digit lies beyond the scale in format version 2. What the rule reads is decided
// when the profile compiles. A format version 2 profile reads a listed source column from the source and nothing else: a
// blank or an unreadable cell is blank or unreadable, and the field of the same name does not stand in for it. A name that is
// only a field is read as that field, which a rule wrote earlier. Format version 1 keeps its reading: the column, and the
// field of that name when the column is blank or unreadable.
internal sealed class SourceAbsoluteQuantityRule(string from, ReadSource? read, NumberFormatInfo format, SourceNumberTarget target) : INormalizationRule
{
    public string RuleId => "quantity.absolute";

    public RulePhase Phase => RulePhase.Derive;

    public IReadOnlyList<FieldId> Reads { get; } = [];

    public IReadOnlyList<FieldId> Writes => [new(target.To)];

    public static SourceAbsoluteQuantityRule Create(RuleCall call, FieldSchema schema, RuleSettings settings)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(settings);
        var from = call.Strings["from"];
        var to = call.Strings["to"];
        return new SourceAbsoluteQuantityRule(
            from,
            SourceNumbers.ReadOf(settings, from, schema),
            settings.Culture.NumberFormat,
            new SourceNumberTarget("quantity.absolute", to, schema.Scale(to), settings.Midpoint, settings.RefuseBeyondScale));
    }

    public void Apply(ref RowContext row) =>
        row = read switch
        {
            null => FromEither(row),
            ReadSource.Column => FromColumn(row),
            _ => FromField(row),
        };

    private RowContext FromColumn(RowContext row)
    {
        var raw = row.Raw.TryGetValue(from, out var value) ? value : null;
        var rawText = InvariantText.Of(raw);
        var cell = SourceNumbers.Read(raw, format);
        return cell.Kind switch
        {
            SourceReadKind.Value => target.Write(row, decimal.Abs(cell.Number), rawText),
            SourceReadKind.Blank => target.Blank(row, rawText),
            _ => target.Reject(row, cell.Code, rawText),
        };
    }

    // The field holds a number that was fitted to its own scale when it was written. It is fitted again to this field's.
    private RowContext FromField(RowContext row) =>
        DecimalCells.Of(row, from) switch
        {
            { } held => target.Write(row, decimal.Abs(held), row.Display(from)),
            null => target.Unestablished(row, from, "DecimalParse"),
        };

    private RowContext FromEither(RowContext row)
    {
        var raw = row.Raw.TryGetValue(from, out var value) ? value : null;
        var rawText = InvariantText.Of(raw);
        var earlier = DecimalCells.Of(row, from);
        var cell = SourceNumbers.Read(raw, format);
        return cell.Kind switch
        {
            SourceReadKind.Value => target.Write(row, decimal.Abs(cell.Number), rawText),
            SourceReadKind.Blank when earlier is { } quantity => target.Write(row, decimal.Abs(quantity), rawText),
            SourceReadKind.Blank => target.Blank(row, rawText),
            _ when earlier is { } quantity => target.Write(row, decimal.Abs(quantity), rawText),
            _ => target.Reject(row, cell.Code, rawText),
        };
    }
}
