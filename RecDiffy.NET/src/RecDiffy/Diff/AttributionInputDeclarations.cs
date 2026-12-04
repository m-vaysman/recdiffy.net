using System.Collections.Immutable;

namespace RecDiffy;

#pragma warning disable MA0182
// Called by RecDiffy.RulePacks.Trading and RecDiffy.Tests via InternalsVisibleTo, as AttributionRegistration is.
internal static class AttributionInputDeclarations
#pragma warning restore MA0182
{
    // Records what a registered attribution reads. An attribution that is never declared stays unknown.
    public static RuleRegistry DeclareAttributionInputs(this RuleRegistry registry, string name, AttributionInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(inputs);
        return registry.Attributions.Find(name) is null
            ? throw new ArgumentException($"Attribution '{name}' is not registered, so its inputs cannot be declared.", nameof(name))
            : registry with { Attributions = registry.Attributions with { Inputs = registry.Attributions.Inputs.SetItem(name, inputs) } };
    }

    public static AttributionInputs? InputsOf(this AttributionRegistry attributions, string? name)
    {
        ArgumentNullException.ThrowIfNull(attributions);
        return name is not null && attributions.Inputs.TryGetValue(name, out var inputs) ? inputs : null;
    }
}
