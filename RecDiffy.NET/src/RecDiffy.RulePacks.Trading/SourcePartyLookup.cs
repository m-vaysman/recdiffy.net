using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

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
