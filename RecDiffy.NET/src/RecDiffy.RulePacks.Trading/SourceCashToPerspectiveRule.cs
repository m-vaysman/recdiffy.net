using System.Globalization;
using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

// cash.toPerspective. A dealer-view row reports cash in the dealer's perspective, so its net cash is negated to the internal view
// (product issue 73). Any other perspective, and a null or non-decimal amount, is left as read. Accrued is not touched.
// What perspective reads is decided when the profile compiles: a format version 2 profile reads a listed source column from
// the source and nothing else, and a name that is only a field as the field. A blank perspective is not the inverting one. A
// perspective that is not established, a field that holds nothing the source stated or a column the row lacks, is never read
// as "do not invert": the amount is written as unknown. Format version 1 keeps its reading: the field's display text, then the
// source cell.
internal sealed class SourceCashToPerspectiveRule(string to, string perspective, string invertWhen, ReadSource? read) : INormalizationRule
{
    public string RuleId => "cash.toPerspective";

    public RulePhase Phase => RulePhase.Derive;

    public IReadOnlyList<FieldId> Reads { get; } = [new(to)];

    public IReadOnlyList<FieldId> Writes => [new(to)];

    public static SourceCashToPerspectiveRule Create(RuleCall call, FieldSchema schema, RuleSettings settings)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(settings);
        var perspective = call.Strings["perspective"];
        return new SourceCashToPerspectiveRule(
            call.Strings["to"],
            perspective,
            call.Strings["invertWhen"],
            settings.Columns is null ? null : SourceInputs.Reading(settings, perspective, schema));
    }

    public void Apply(ref RowContext row) =>
        row = DecimalCells.Of(row, to) is { } amount ? Converted(row, amount, PerspectiveOf(row)) : row;

    private TextInput PerspectiveOf(RowContext row) =>
        read is { } source
            ? SourceInputs.Text(row, source, perspective)
            : SourceInputs.LegacyText(row, perspective, read) is { } text ? TextInput.Of(text) : TextInput.Blank;

    private RowContext Converted(RowContext row, decimal amount, TextInput held) =>
        held switch
        {
            { State: InputState.Unknown } => row.Write(to, CanonicalCell.Null(FieldType.Decimal, held.Why), RuleId, row.Display(to), null),
            _ when string.Equals(held.Text, invertWhen, StringComparison.Ordinal) => Negate(row, amount),
            _ => row,
        };

    // Zero minus the amount, so a zero amount stays a positive zero.
    private RowContext Negate(RowContext row, decimal amount)
    {
        var negated = 0m - amount;
        return row.Write(to, CanonicalCell.FromDecimal(negated), RuleId, row.Display(to), negated.ToString(CultureInfo.InvariantCulture));
    }
}
