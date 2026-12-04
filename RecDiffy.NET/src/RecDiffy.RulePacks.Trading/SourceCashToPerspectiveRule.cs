using System.Globalization;
using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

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

    private RowContext Negate(RowContext row, decimal amount)
    {
        var negated = 0m - amount;
        return row.Write(to, CanonicalCell.FromDecimal(negated), RuleId, row.Display(to), negated.ToString(CultureInfo.InvariantCulture));
    }
}
