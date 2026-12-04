using System.Globalization;
using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

internal enum InputState
{
    Value,
    Blank,
    Unknown,
}

// What one text argument of a trading rule is on one row in a format version 2 profile: a value, a blank the source states, or
// not established. Why names the reason an input that is not established is not: a column the row lacks, or a field that holds
// nothing the source stated. A blank is an answer. An input that is not established is never read as one.
internal readonly record struct TextInput(InputState State, string? Text, EmptyReason Why)
{
    public static TextInput Blank { get; } = new(InputState.Blank, null, EmptyReason.NotEmpty);

    public static TextInput Of(string text) => new(InputState.Value, text, EmptyReason.NotEmpty);

    public static TextInput Unknown(EmptyReason why) => new(InputState.Unknown, null, why);
}

// The same for a number. A number the rule could not read from a source cell is not established either, and carries the
// diagnostic code and the cell's text so the rule can report it as decimal.parse does.
internal readonly record struct NumberInput(InputState State, decimal Number, EmptyReason Why, string? Refusal, string? RawText)
{
    public static NumberInput Blank { get; } = new(InputState.Blank, 0m, EmptyReason.NotEmpty, null, null);

    public static NumberInput Of(decimal number) => new(InputState.Value, number, EmptyReason.NotEmpty, null, null);

    public static NumberInput Unknown(EmptyReason why) => new(InputState.Unknown, 0m, why, null, null);

    public static NumberInput Unreadable(string refusal, string? rawText) => new(InputState.Unknown, 0m, EmptyReason.Unreadable, refusal, rawText);
}

// The reads of the trading rules that name a column or a field. A format version 2 side decides what an argument names when the
// rule is built, so a rule reads the one thing the compiled profile says and never the other.
internal static class SourceInputs
{
    // The column when the side lists one, and otherwise the field, as the compiled profile recorded it. A name that is neither
    // stands for the column: the compiler refuses that profile, so the answer only has to be total.
    public static ReadSource Reading(RuleSettings settings, string name, FieldSchema schema)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(schema);
        return settings.Read(ReadTarget.ColumnElseField, name, schema)?.Source ?? ReadSource.Column;
    }

    public static TextInput Text(RowContext row, ReadSource source, string name) =>
        source is ReadSource.Column ? TextColumn(row, name) : TextField(row, name);

    public static NumberInput Number(RowContext row, ReadSource source, string name, NumberFormatInfo format) =>
        source is ReadSource.Column ? NumberColumn(row, name, format) : NumberField(row, name);

    // A cell the row has is read as trimmed text, and a blank one is a blank. A column the row lacks is not a blank.
    private static TextInput TextColumn(RowContext row, string name) =>
        row.Raw.TryGetValue(name, out var raw)
            ? InvariantText.Of(raw)?.Trim() switch
            {
                { Length: > 0 } text => TextInput.Of(text),
                _ => TextInput.Blank,
            }
            : TextInput.Unknown(EmptyReason.ColumnAbsent);

    // A field that holds a value is that value, and one whose source stated a blank is a blank. Every other empty field is not
    // established, whatever emptied it.
    private static TextInput TextField(RowContext row, string name) =>
        (row.Display(name), row.EmptyReasonOf(name)) switch
        {
            ({ } text, _) => TextInput.Of(text),
            (_, EmptyReason.BlankInSource) => TextInput.Blank,
            (_, EmptyReason.NotEmpty) => TextInput.Unknown(EmptyReason.Unreadable),
            (_, var why) => TextInput.Unknown(why),
        };

    private static NumberInput NumberColumn(RowContext row, string name, NumberFormatInfo format) =>
        row.Raw.TryGetValue(name, out var raw)
            ? SourceNumbers.Read(raw, format) switch
            {
                { Kind: SourceReadKind.Value } read => NumberInput.Of(read.Number),
                { Kind: SourceReadKind.Blank } => NumberInput.Blank,
                var refused => NumberInput.Unreadable(refused.Code, InvariantText.Of(raw)),
            }
            : NumberInput.Unknown(EmptyReason.ColumnAbsent);

    private static NumberInput NumberField(RowContext row, string name) =>
        (DecimalCells.Of(row, name), row.EmptyReasonOf(name)) switch
        {
            ({ } number, _) => NumberInput.Of(number),
            (_, EmptyReason.BlankInSource) => NumberInput.Blank,
            (_, EmptyReason.NotEmpty) => NumberInput.Unreadable("DecimalParse", row.Display(name)),
            (_, var why) => NumberInput.Unknown(why),
        };

    // Format version 1 only: the rule's compiled read is null there, and a rule that holds one has no use for this read.
    public static string? LegacyText(RowContext row, string name, object? compiledRead) =>
        compiledRead is null
            ? row.Display(name) ?? (row.Raw.TryGetValue(name, out var raw) ? InvariantText.Of(raw)?.Trim() : null)
            : throw FormatOneOnly();

    public static decimal LegacyNumber(RowContext row, string name, NumberFormatInfo format, object? compiledRead) =>
        compiledRead is null
            ? (
                row.Raw.TryGetValue(name, out var raw) && SourceNumbers.Read(raw, format) is { Kind: SourceReadKind.Value } read ? read.Number : (decimal?)null,
                row.Values.TryGetValue(name, out var cell) && !cell.IsNull ? cell.Number : (decimal?)null) switch
            {
                ({ } fromSource, _) => fromSource,
                (null, { } earlier) => earlier,
                _ => 0m,
            }
            : throw FormatOneOnly();

    private static InvalidOperationException FormatOneOnly() =>
        new("The format version 1 read was called by a rule that holds a compiled read.");
}
