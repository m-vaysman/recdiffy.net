using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

// Replaced by SourcePartyLookup (product issue 73): reads the field before the column and reads an input that is not established as a blank. Nothing selects it.
[Obsolete("Replaced by SourcePartyLookup: reads the field before the column and reads an input that is not established as a blank. See product issue 73.")]
internal static class PartyLookup
{
    public static RowContext Lei(RowContext row, string from, string to, string ruleId)
    {
        var lei = WhenMatcher.Text(row, from);
        return lei switch
        {
            null or "" => row,
            var code when row.Reference.LeiToCode.TryGetValue(code, out var party) => Write(row, to, party, ruleId, code),
            var code => row.Diagnose("UnknownParty", DiagnosticSeverity.Invalid, ruleId, to, code),
        };
    }

    public static RowContext Alias(RowContext row, string from, string to, string ruleId) =>
        row.IsNull(to) ? Lookup(row, WhenMatcher.Text(row, from), to, ruleId) : row;

    private static RowContext Lookup(RowContext row, string? alias, string to, string ruleId) => alias switch
    {
        null or "" => row,
        var name when row.Reference.AliasToCode.TryGetValue(name, out var party) => Write(row, to, party, ruleId, name),
        var name => row.Diagnose("UnknownParty", DiagnosticSeverity.Invalid, ruleId, to, name),
    };

    private static RowContext Write(RowContext row, string field, string party, string ruleId, string raw)
    {
        var (pool, id) = row.Pool.InternIdentifier("PARTY", "", party);
        return row.WithPool(pool).Write(field, CanonicalCell.FromInterned(FieldType.Identifier, id), ruleId, raw, party);
    }
}
