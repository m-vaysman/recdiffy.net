using System.Collections.Immutable;

namespace RecDiffy;

/// <summary>How an attribution uses a field it reads.</summary>
public enum AttributionInputRole
{
    /// <summary>A number the attribution's arithmetic adds, subtracts or multiplies.</summary>
    Term,

    /// <summary>A value that selects which formula the attribution applies, such as an asset class or a side.</summary>
    Selector,
}

/// <summary>One field an attribution reads, beside the field it explains.</summary>
/// <param name="Field">The field's name.</param>
/// <param name="Role">How the attribution uses the field.</param>
internal sealed record AttributionInput(string Field, AttributionInputRole Role);

/// <summary>
/// What a registered attribution states it reads: every numeric term of its formula and every field that selects the formula.
/// The field it explains is not an input. An attribution that states nothing has no declaration.
/// </summary>
/// <param name="Inputs">The inputs, terms first, each in the order the attribution states them.</param>
internal sealed record AttributionInputs(ImmutableArray<AttributionInput> Inputs)
{
    public static AttributionInputs Of(string[] terms, string[] selectors) =>
        new([
            .. terms.Select(field => new AttributionInput(field, AttributionInputRole.Term)),
            .. selectors.Select(field => new AttributionInput(field, AttributionInputRole.Selector)),
        ]);

    public IEnumerable<string> Terms => Inputs.Where(input => input.Role is AttributionInputRole.Term).Select(input => input.Field);

    public IEnumerable<string> Selectors => Inputs.Where(input => input.Role is AttributionInputRole.Selector).Select(input => input.Field);
}

// Called by RecDiffy.RulePacks.Trading and RecDiffy.Tests via InternalsVisibleTo, as AttributionRegistration is.
#pragma warning disable MA0182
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
