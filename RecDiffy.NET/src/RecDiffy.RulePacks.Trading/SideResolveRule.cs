using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

// Replaced by CultureSideResolveRule (#158). It reads a text quantity with the invariant culture whatever the profile
// declares, and a raw number through the server's culture, so the sign that picks a side can be lost.
[Obsolete("Replaced by CultureSideResolveRule: reads the quantity with the invariant culture whatever the profile declares, and a raw number through the server's culture. See #158.")]
internal sealed class SideResolveRule(string code, string quantity, string? invertWhen, string perspective, string asset) : INormalizationRule
{
    public string RuleId => "side.resolve";

    public RulePhase Phase => RulePhase.Derive;

    public IReadOnlyList<FieldId> Reads => [new(asset)];

    public IReadOnlyList<FieldId> Writes => [new("Side")];

    public void Apply(ref RowContext row) =>
        row = SideResolution.Apply(row, code, quantity, invertWhen, perspective, asset, RuleId);
}
