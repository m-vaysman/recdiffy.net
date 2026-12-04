using System.Collections.Immutable;

namespace RecDiffy;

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
#pragma warning disable MA0182
