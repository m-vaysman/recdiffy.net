using System.Globalization;
using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

// Replaced by SourceSideResolveRule (product issue 73): reads the quantity from the field of the same name when the listed column is blank or unreadable, and reads the code and perspective from the field before the column. Nothing selects it.
[Obsolete("Replaced by SourceSideResolveRule: reads the quantity from the field of the same name when the listed column is blank or unreadable, and reads the code and perspective from the field before the column. See product issue 73.")]
internal sealed class CultureSideResolveRule(string code, string quantity, string? invertWhen, string perspective, string asset, NumberFormatInfo format) : INormalizationRule
{
    public string RuleId => "side.resolve";

    public RulePhase Phase => RulePhase.Derive;

    public IReadOnlyList<FieldId> Reads => [new(asset)];

    public IReadOnlyList<FieldId> Writes => [new("Side")];

    public void Apply(ref RowContext row) =>
        row = CultureSideResolution.Apply(row, code, quantity, invertWhen, perspective, asset, format, RuleId);
}
