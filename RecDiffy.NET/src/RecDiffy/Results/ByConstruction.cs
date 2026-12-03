namespace RecDiffy;

// The fields the committing pass matched on exactly. They are equal by construction: they establish identity and are no
// comparison. A conserved field is not among them, because the pass matched on its sum and the entry compares it.
internal static class ByConstruction
{
    private static readonly string[] SharedRefKey = ["Counterparty", "TradeRef"];

    public static IReadOnlySet<string> Fields(PathDeclaration path, string passId) =>
        path.Passes
            .Where(pass => string.Equals(pass.Id, passId, StringComparison.Ordinal))
            .SelectMany(pass => pass.Pass switch
            {
                "match.naturalKey" => pass.Key,
                "match.sharedRef" => pass.Key.Count is 0 ? SharedRefKey : pass.Key,
                "match.groupSum" => [.. pass.Block.Except(pass.Conserve, StringComparer.Ordinal)],
                _ => [],
            })
            .ToHashSet(StringComparer.Ordinal);
}

// Version 2: how each field is obtained when an entry holds several rows on a side. A pass declares a sum for each field it
// conserves, and a field can declare "sum" or "same" under the path's diff. Any other compared field is left out of such an entry.
internal sealed record Combining(IReadOnlySet<string> Sum, IReadOnlySet<string> Same)
{
    public bool Declares(string field) => Sum.Contains(field) || Same.Contains(field);

    public static Combining Of(DiffPlan plan, PathDeclaration path, string passId) => new(
        path.Passes
            .Where(pass => string.Equals(pass.Id, passId, StringComparison.Ordinal))
            .SelectMany(pass => pass.Conserve)
            .Concat(plan.Steps.Where(step => step.Combine is "sum").Select(step => step.Field.Name))
            .ToHashSet(StringComparer.Ordinal),
        plan.Steps.Where(step => step.Combine is "same").Select(step => step.Field.Name).ToHashSet(StringComparer.Ordinal));
}
