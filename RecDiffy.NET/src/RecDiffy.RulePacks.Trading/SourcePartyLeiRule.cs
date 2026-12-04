using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

// party.resolveLei. Looks the LEI up in the reference data and writes the party it names (product issue 73). What from reads is
// decided when the profile compiles: a format version 2 profile reads a listed source column from the source and nothing else,
// and a name that is only a field as the field. A LEI that is not established writes the party as unknown. Format version 1
// keeps its reading: the field's display text, then the source cell.
internal sealed class SourcePartyLeiRule(string from, string to, ReadSource? read) : INormalizationRule
{
    public string RuleId => "party.resolveLei";

    public RulePhase Phase => RulePhase.Identify;

    public IReadOnlyList<FieldId> Reads { get; } = [];

    public IReadOnlyList<FieldId> Writes => [new(to)];

    public static SourcePartyLeiRule Create(RuleCall call, FieldSchema schema, RuleSettings settings)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(settings);
        var from = call.Strings["from"];
        return new SourcePartyLeiRule(from, call.Strings["to"], settings.Columns is null ? null : SourceInputs.Reading(settings, from, schema));
    }

    public void Apply(ref RowContext row) => row = SourcePartyLookup.Lei(row, SourcePartyLookup.Input(row, read, from), to, RuleId);
}
