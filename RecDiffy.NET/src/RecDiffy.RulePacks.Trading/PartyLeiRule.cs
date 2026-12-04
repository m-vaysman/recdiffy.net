using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

// Replaced by SourcePartyLeiRule (product issue 73): reads the field before the column and reads an input that is not established as a blank. Nothing selects it.
[Obsolete("Replaced by SourcePartyLeiRule: reads the field before the column and reads an input that is not established as a blank. See product issue 73.")]
internal sealed class PartyLeiRule(string from, string to) : INormalizationRule
{
    public string RuleId => "party.resolveLei";

    public RulePhase Phase => RulePhase.Identify;

    public IReadOnlyList<FieldId> Reads { get; } = [];

    public IReadOnlyList<FieldId> Writes => [new(to)];

    public void Apply(ref RowContext row) => row = PartyLookup.Lei(row, from, to, RuleId);
}
