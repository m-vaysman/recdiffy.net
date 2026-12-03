namespace RecDiffy;

// A match.groupSum pass may declare, per conserved field, an absolute tolerance within which the sum of the many side still
// conserves the value on the one side. It is a format version 2 member. Each check names the pass and the field, and a tolerance the
// engine could only guess at is refused: one on a field the pass does not conserve, a negative one, one finer than the field's
// scale (it would read as 0), and one beside a tolerance the same field declares for its comparison.
internal static class StrictConserveTolerance
{
    private const string UnknownField = "ConserveToleranceUnknownField";
    private const string Negative = "ConserveToleranceNegative";
    private const string BeyondScale = "ConserveToleranceBeyondScale";
    private const string WithFieldTolerance = "ConserveToleranceWithFieldTolerance";
    private const string NeedsVersion2 = "ConserveToleranceNeedsVersion2";

    public static IEnumerable<ProfileError> Errors(ProfileDocument document) =>
        document.Paths.SelectMany(path => path.Passes
            .Where(pass => pass.ConserveTolerance is not null)
            .SelectMany(pass => pass.ConserveTolerance!
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .SelectMany(pair => FieldErrors(document, path, pass, pair.Key, pair.Value))));

    // A document built in code can carry the member whatever its format version. Only version 2 runs it, so any other version refuses it.
    public static IEnumerable<ProfileError> OutsideVersion2(ProfileDocument document) =>
        document.Paths.SelectMany(path => path.Passes
            .Where(pass => pass.ConserveTolerance is not null)
            .Select(pass => new ProfileError(
                NeedsVersion2,
                $"Path '{path.Id}' pass '{pass.Id}' declares conserveTolerance, which only format version 2 reads. This profile is format version {document.FormatVersion.ToInvariant()}.")));

    private static IEnumerable<ProfileError> FieldErrors(ProfileDocument document, PathDeclaration path, PassDeclaration pass, string field, decimal tolerance)
    {
        var location = $"Path '{path.Id}' pass '{pass.Id}' conserveTolerance.{field}";
        var declared = document.Fields.FirstOrDefault(candidate => string.Equals(candidate.Name, field, StringComparison.Ordinal));
        var ownTolerance = path.Diff?.Fields.TryGetValue(field, out var diff) is true && diff.Tolerance.Kind is not "Exact" ? diff.Tolerance.Kind : null;
        return (pass.Conserve.Contains(field, StringComparer.Ordinal), tolerance, declared) switch
        {
            (false, _, _) =>
                [new ProfileError(UnknownField, $"{location}: pass '{pass.Id}' does not conserve '{field}'. Name a field in its conserve list, or remove the entry.")],
            (_, < 0m, _) =>
                [new ProfileError(Negative, $"{location}: {tolerance.ToInvariant()} is negative. A tolerance is a distance, so write 0 or more.")],
            (_, _, { Scale: >= 0 and <= 28 } scaled) when decimal.Round(tolerance, scaled.Scale) != tolerance =>
                [new ProfileError(BeyondScale, $"{location}: {tolerance.ToInvariant()} is finer than the {scaled.Scale.ToInvariant()} decimal places '{field}' keeps, so it would read as {decimal.Round(tolerance, scaled.Scale).ToInvariant()}. Write at most {scaled.Scale.ToInvariant()} decimal places, or 0 for an exact sum.")],
            _ when ownTolerance is not null =>
                [new ProfileError(WithFieldTolerance, $"{location}: path '{path.Id}' also declares a {ownTolerance} tolerance for '{field}' under diff.fields. A conserved sum declares its tolerance once. Remove one of them.")],
            _ => [],
        };
    }
}
