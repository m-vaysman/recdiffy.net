using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

#pragma warning disable MA0182
// Replaced by FallbackPartyAliasRule (#291). PartyAliasRule declares no read of to, so compile rejects it after party.resolveLei as AmbiguousWrite.
[Obsolete("Replaced by FallbackPartyAliasRule: declares a read of 'to' so it can follow party.resolveLei as a fallback without AmbiguousWrite. See #291.")]
internal sealed class PartyAliasRule(string from, string to) : INormalizationRule
#pragma warning restore MA0182
{
    public string RuleId => "party.resolveAlias";

    public RulePhase Phase => RulePhase.Identify;

    public IReadOnlyList<FieldId> Reads { get; } = [];

    public IReadOnlyList<FieldId> Writes => [new(to)];

    public void Apply(ref RowContext row) => row = PartyLookup.Alias(row, from, to, RuleId);
}
