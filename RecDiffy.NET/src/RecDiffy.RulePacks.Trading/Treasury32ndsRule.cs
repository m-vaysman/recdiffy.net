using System.Globalization;
using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

// Replaced by Scaled32ndsRule (#170). It rounds to a fixed scale 6 with ToEven, not the field's scale and the profile midpoint.
[Obsolete("Replaced by Scaled32ndsRule: rounds to a fixed scale 6 with ToEven instead of the field's scale and the profile midpoint. See #170.")]
internal sealed class Treasury32ndsRule(string from, string to) : INormalizationRule
{
    public string RuleId => "price.from32nds";

    public RulePhase Phase => RulePhase.Parse;

    public IReadOnlyList<FieldId> Reads { get; } = [];

    public IReadOnlyList<FieldId> Writes => [new(to)];

    public void Apply(ref RowContext row) =>
        row = Treasury32nds.Apply(row, from, to, 6, MidpointMode.ToEven, RuleId);
}
