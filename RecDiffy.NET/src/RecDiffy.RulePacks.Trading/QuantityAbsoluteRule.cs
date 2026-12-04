using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

// Replaced by AbsoluteQuantityRule (#147). quantity.absolute is registered to the new rule; nothing creates this one.
[Obsolete("Replaced by AbsoluteQuantityRule: drops int and long raw quantities and writes a silent null for unreadable text. See #147.")]
internal sealed class QuantityAbsoluteRule(string from, string to) : INormalizationRule
{
    public string RuleId => "quantity.absolute";

    public RulePhase Phase => RulePhase.Derive;

    public IReadOnlyList<FieldId> Reads { get; } = [];

    public IReadOnlyList<FieldId> Writes => [new(to)];

    public void Apply(ref RowContext row) =>
        row = QuantityAbsolute.Apply(row, from, to, RuleId);
}
