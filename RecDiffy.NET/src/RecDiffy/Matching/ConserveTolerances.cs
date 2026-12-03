namespace RecDiffy;

// What a match.groupSum pass declares as the tolerance of its conserved sums (format version 2). A field with no entry, or with
// 0, conserves exactly. A pass that declares no field a distance past 0 conserves exactly in every field and runs the search it
// always ran.
internal static class ConserveTolerances
{
    // The tolerance of each conserved field in the order of the pass's conserve list, or null when every field conserves exactly.
    public static decimal[]? Aligned(PassDeclaration pass) =>
        pass is { Pass: "match.groupSum", ConserveTolerance: { Count: > 0 } declared }
            && pass.Conserve.Select(field => declared.GetValueOrDefault(field)).ToArray() is var aligned
            && aligned.Any(tolerance => tolerance > 0m)
            ? aligned
            : null;

    // The fields that declare a tolerance past 0, with that tolerance.
    public static IReadOnlyDictionary<string, decimal> Declared(PassDeclaration pass) =>
        pass is { Pass: "match.groupSum", ConserveTolerance: { Count: > 0 } declared }
            ? declared.Where(pair => pair.Value > 0m && pass.Conserve.Contains(pair.Key, StringComparer.Ordinal)).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal)
            : new Dictionary<string, decimal>(StringComparer.Ordinal);
}
