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
