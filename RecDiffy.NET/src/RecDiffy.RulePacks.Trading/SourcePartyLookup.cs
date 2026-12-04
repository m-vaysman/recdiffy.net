using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

// The reference-data lookup of party.resolveLei and party.resolveAlias, and what each does with an input that is not
// established (product issue 73): the party is written as unknown, and nothing is guessed. A blank the source states writes
// nothing. A format version 1 side reads its input as it always did: the field's display text, then the source cell.
internal static class SourcePartyLookup
{
    public static TextInput Input(RowContext row, ReadSource? read, string from) =>
        read is { } source
            ? SourceInputs.Text(row, source, from)
            : SourceInputs.LegacyText(row, from, read) is { Length: > 0 } text ? TextInput.Of(text) : TextInput.Blank;

    public static RowContext Lei(RowContext row, TextInput input, string to, string ruleId) =>
        input switch
        {
            { State: InputState.Unknown } => Unknown(row, input, to, ruleId),
            { State: InputState.Blank } => row,
            _ when row.Reference.LeiToCode.TryGetValue(input.Text!, out var party) => Write(row, to, party, ruleId, input.Text!),
            _ => row.Diagnose("UnknownParty", DiagnosticSeverity.Invalid, ruleId, to, input.Text),
        };

    public static RowContext Alias(RowContext row, TextInput input, string to, string ruleId) =>
        input switch
        {
            { State: InputState.Unknown } => Unknown(row, input, to, ruleId),
            { State: InputState.Blank } => row,
            _ when row.Reference.AliasToCode.TryGetValue(input.Text!, out var party) => Write(row, to, party, ruleId, input.Text!),
            _ => row.Diagnose("UnknownParty", DiagnosticSeverity.Invalid, ruleId, to, input.Text),
        };

    // The alias is a fallback for a party the LEI did not give. A counterparty that holds nothing because no rule wrote it, or
    // because the source states it blank, is open to it. One that is unknown for any other reason stays unknown.
    public static bool Open(RowContext row, string to) =>
        row.IsNull(to) && row.EmptyReasonOf(to) is EmptyReason.NeverWritten or EmptyReason.BlankInSource;

    private static RowContext Unknown(RowContext row, TextInput input, string to, string ruleId) =>
        row.Write(to, CanonicalCell.Null(FieldType.Identifier, input.Why), ruleId, null, null);

    private static RowContext Write(RowContext row, string field, string party, string ruleId, string raw)
    {
        var (pool, id) = row.Pool.InternIdentifier("PARTY", "", party);
        return row.WithPool(pool).Write(field, CanonicalCell.FromInterned(FieldType.Identifier, id), ruleId, raw, party);
    }
}
