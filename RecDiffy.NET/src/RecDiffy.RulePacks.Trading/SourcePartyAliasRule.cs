using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

// party.resolveAlias. Looks the name up in the reference data and writes the party it names, when the counterparty is still
// empty (product issue 73), so it can follow party.resolveLei on the same field as a fallback. What from reads is decided when
// the profile compiles: a format version 2 profile reads a listed source column from the source and nothing else, and a name
// that is only a field as the field. A name that is not established writes the party as unknown, and a counterparty that is
// unknown, because its LEI was not established, is not filled. Format version 1 keeps its reading and fills any empty counterparty.
internal sealed class SourcePartyAliasRule(string from, string to, ReadSource? read) : INormalizationRule
{
    public string RuleId => "party.resolveAlias";

    public RulePhase Phase => RulePhase.Identify;

    public IReadOnlyList<FieldId> Reads => [new(to)];

    public IReadOnlyList<FieldId> Writes => [new(to)];

    public static SourcePartyAliasRule Create(RuleCall call, FieldSchema schema, RuleSettings settings)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(settings);
        var from = call.Strings["from"];
        return new SourcePartyAliasRule(from, call.Strings["to"], settings.Columns is null ? null : SourceInputs.Reading(settings, from, schema));
    }

    public void Apply(ref RowContext row) =>
        row = Open(row) ? SourcePartyLookup.Alias(row, SourcePartyLookup.Input(row, read, from), to, RuleId) : row;

    private bool Open(RowContext row) => read is null ? row.IsNull(to) : SourcePartyLookup.Open(row, to);
}
