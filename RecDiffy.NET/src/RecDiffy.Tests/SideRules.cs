using System.Globalization;
using RecDiffy.Rules;
using RecDiffy.RulePacks.Trading;

namespace RecDiffy.Tests;

// Builds a registered rule the way compile does, with one side's settings.
internal sealed class SideRules(RuleSettings settings)
{
    public INormalizationRule Build(string ruleId, IReadOnlyDictionary<string, string> strings, IReadOnlyDictionary<string, IReadOnlyList<string>>? lists = null)
    {
        var call = new RuleCall(
            ruleId,
            null,
            strings,
            lists ?? new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal),
            new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal));
        var schema = new FieldSchema(
        [
            new FieldDeclaration("Quantity", FieldType.Decimal, FieldRole.Economic, 2),
            new FieldDeclaration("Parsed", FieldType.Decimal, FieldRole.Economic, 4),
            new FieldDeclaration("Day", FieldType.Date, FieldRole.Economic, 0),
        ]);
        var registry = TradingRulePack.AddTo(RuleRegistry.CreateCore());
        return registry.TryGet(ruleId, out var registration)
            ? registration.CreateWithSettings(call, schema, settings)
            : throw new InvalidOperationException($"{ruleId} is not registered.");
    }
}
