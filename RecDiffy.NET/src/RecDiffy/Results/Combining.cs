namespace RecDiffy;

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
