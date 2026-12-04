using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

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
