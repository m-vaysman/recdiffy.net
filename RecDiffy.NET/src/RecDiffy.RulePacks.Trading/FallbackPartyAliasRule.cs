using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

// Replaced by SourcePartyAliasRule (product issue 73): reads the field before the column and reads an input that is not established as a blank, and fills a counterparty that is unknown. Nothing selects it.
[Obsolete("Replaced by SourcePartyAliasRule: reads the field before the column and reads an input that is not established as a blank, and fills a counterparty that is unknown. See product issue 73.")]
internal sealed class FallbackPartyAliasRule(string from, string to) : INormalizationRule
{
    public string RuleId => "party.resolveAlias";

    public RulePhase Phase => RulePhase.Identify;

    public IReadOnlyList<FieldId> Reads => [new(to)];

    public IReadOnlyList<FieldId> Writes => [new(to)];

    public void Apply(ref RowContext row) => row = PartyLookup.Alias(row, from, to, RuleId);
}
