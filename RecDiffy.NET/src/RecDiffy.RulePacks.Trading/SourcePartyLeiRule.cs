using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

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
