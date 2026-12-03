namespace RecDiffy;

// In a profile of format version 2, a path that can combine rows must say how every field it compares is obtained on a combined
// entry: "sum" adds the members, "same" requires them to hold one value, "none" leaves the field out of combined entries. A pass
// also covers a field itself, by conserving it (a sum) or by matching on it (equal by construction). Only match.groupSum commits
// an entry that holds more than one row on a side: the other passes are one row against one row (PairPass.Cardinality).
internal static class StrictCombine
{
    private const string UnknownCombine = "UnknownCombine";
    private const string CombineSumNeedsDecimal = "CombineSumNeedsDecimal";
    private const string CombineContradictsConserve = "CombineContradictsConserve";
    private const string MissingCombine = "MissingCombine";
    private const string CombiningPass = "match.groupSum";

    public static IEnumerable<ProfileError> Errors(ProfileDocument document) =>
        document.Paths.SelectMany(path => DeclaredErrors(document, path).Concat(MissingErrors(document, path)));

    private static IEnumerable<ProfileError> DeclaredErrors(ProfileDocument document, PathDeclaration path) =>
        (path.Diff?.Fields ?? new Dictionary<string, FieldDiffDeclaration>(StringComparer.Ordinal))
            .Where(pair => pair.Value.Combine is not null)
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .SelectMany(pair => FieldErrors(document, path, pair.Key, pair.Value.Combine!));

    private static IEnumerable<ProfileError> FieldErrors(ProfileDocument document, PathDeclaration path, string field, string combine)
    {
        var location = $"Path '{path.Id}' diff.fields.{field}.combine";
        var type = document.Fields.FirstOrDefault(declared => string.Equals(declared.Name, field, StringComparison.Ordinal))?.Type;
        var conservedBy = path.Passes.FirstOrDefault(pass => pass.Conserve.Contains(field, StringComparer.Ordinal));
        return combine switch
        {
            "sum" when type is not null and not FieldType.Decimal =>
                [new ProfileError(CombineSumNeedsDecimal, $"{location}: 'sum' adds numbers, but '{field}' is a {type}. Declare \"same\" or \"none\", or leave combine out.")],
            "same" or "none" when conservedBy is not null =>
                [new ProfileError(CombineContradictsConserve, $"{location}: pass '{conservedBy.Id}' conserves '{field}', which sums it, so '{combine}' contradicts it. Remove one of them.")],
            "sum" or "same" or "none" => [],
            _ => [new ProfileError(UnknownCombine, $"{location}: '{combine}' is not a way to combine rows. Write \"sum\", \"same\" or \"none\".")],
        };
    }

    private static IEnumerable<ProfileError> MissingErrors(ProfileDocument document, PathDeclaration path)
    {
        var combining = path.Passes.Where(pass => string.Equals(pass.Pass, CombiningPass, StringComparison.Ordinal)).ToArray();
        var declared = path.Diff?.Fields ?? new Dictionary<string, FieldDiffDeclaration>(StringComparer.Ordinal);
        return combining.Length is 0
            ? []
            : document.Fields
                .Where(field => field.Role is FieldRole.Key or FieldRole.Economic)
                .Where(field => declared.TryGetValue(field.Name, out var diff) is false || diff.Combine is null)
                .Select(field => (Field: field.Name, Uncovered: combining.Where(pass => Covers(pass, field.Name) is false).Select(pass => $"'{pass.Id}'").ToArray()))
                .Where(item => item.Uncovered.Length > 0)
                .Select(item => new ProfileError(
                    MissingCombine,
                    $"Path '{path.Id}' compares '{item.Field}', but pass {Delimited.Join(',', item.Uncovered)} commits entries that combine rows and neither conserves nor matches on it, and the field declares no way to combine. "
                    + $"Write \"diff\": {{ \"fields\": {{ \"{item.Field}\": {{ \"combine\": \"sum\" }} }} }} (add the members), \"same\" (the members must agree) or \"none\" (leave the field out of combined entries)."));
    }

    private static bool Covers(PassDeclaration pass, string field) =>
        pass.Conserve.Contains(field, StringComparer.Ordinal) || pass.Block.Contains(field, StringComparer.Ordinal);
}
