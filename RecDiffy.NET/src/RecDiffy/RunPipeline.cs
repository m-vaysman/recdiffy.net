using System.Globalization;
using RecDiffy.Results;
using RecDiffy.Rules;

namespace RecDiffy;

internal static class RunPipeline
{
    public static IReconciliationResult Execute(
        CompiledProfile profile,
        IReadOnlyList<RawRecord> left,
        IReadOnlyList<RawRecord> right,
        ReferenceDataSet reference,
        RunOptions options,
        CancellationToken cancellation)
    {
        using var activity = RecDiffyInstrumentation.Source.StartActivity("RecDiffy.Run");
        activity?.SetTag("profile.hash", profile.Hash);
        cancellation.ThrowIfCancellationRequested();
        RecDiffyInstrumentation.RowsRead.Add(left.Count + right.Count);
        DeclaredColumnCheck.Require(profile, left, right);
        var normalized = Intake.Normalize(profile, left, right, reference);
        cancellation.ThrowIfCancellationRequested();
        var consolidatedLeft = Consolidate(profile, "left", normalized.Left);
        var consolidatedRight = Consolidate(profile, "right", normalized.Right);
        var schema = profile.Document.Fields.ToDictionary(field => field.Name, StringComparer.Ordinal);
        var paths = profile.Document.Paths;
        var routes = profile.Reads is { } contract ? contract.Paths.Select(path => path.RouteTyped).ToArray() : null;
        var routed = paths.Select(path => (
            Path: path,
            Match: CascadeMatcher.Run(
                OnPath(consolidatedLeft, path, paths, schema, routes),
                OnPath(consolidatedRight, path, paths, schema, routes),
                path.Passes,
                profile.Document.Fields,
                profile.Document.Limits,
                cancellation))).ToArray();
        cancellation.ThrowIfCancellationRequested();
        RecDiffyInstrumentation.Commits.Add(routed.Sum(item => item.Match.Committed.Count));
        var result = ResultBuilder.Build(profile, reference, routed, consolidatedLeft, consolidatedRight, options, cancellation);
        RecDiffyInstrumentation.Breaks.Add(result.Summary.Break);
        return result;
    }

    // The package argument stays null. Each package is applied afterwards, and passing one here would pack twice.
    private static IReadOnlyList<ConsolidatedRow> Consolidate(CompiledProfile profile, string side, IReadOnlyList<IntakeRow> rows)
    {
        var plan = profile.Document.Consolidation.TryGetValue(side, out var found) ? found : null;
        var collapsed = Consolidation.Run(rows, plan?.Lifecycle, null);
        var use = FieldUse.Of(profile.Document);
        return plan is null ? collapsed : plan.Packages.Aggregate(collapsed, (current, package) => Packages.Pack(current, package, use));
    }

    private static IReadOnlyList<ConsolidatedRow> OnPath(
        IReadOnlyList<ConsolidatedRow> rows,
        PathDeclaration path,
        IReadOnlyList<PathDeclaration> paths,
        IReadOnlyDictionary<string, FieldDeclaration> schema,
        IReadOnlyList<TypedWhen?>? routes) =>
        [.. rows.Where(row => ReferenceEquals(FirstPath(row, paths, schema, routes), path))];

    // The first matching path wins. Two byField routes on different fields can both match, and compile accepts that.
    private static PathDeclaration? FirstPath(
        ConsolidatedRow row,
        IReadOnlyList<PathDeclaration> paths,
        IReadOnlyDictionary<string, FieldDeclaration> schema,
        IReadOnlyList<TypedWhen?>? routes)
    {
        for (var index = 0; index < paths.Count; index++)
        {
            if (OnRoute(paths[index].Route, row, schema, routes?[index], routes is not null))
                return paths[index];
        }

        return null;
    }

    // An unknown route rule matches no row. Compile rejects that rule; a document that skipped compile drops the
    // path.
    // A blank cell reads as the empty text, so `"equals": ""` takes it, as a condition and a side-by-side filter read
    // the same cell (#337).
    private static bool OnRoute(RouteDeclaration route, ConsolidatedRow row, IReadOnlyDictionary<string, FieldDeclaration> schema, TypedWhen? typed, bool version2) =>
        route.Rule switch
        {
            "route.all" => true,
            "route.byField" when typed is not null => TypedWhenTruth.Routes(typed, row.Context),
            "route.byField" when version2 => throw new InvalidOperationException($"The route on '{route.Field}' has no typed route. A profile of format version 2 compiles one for every byField route, and the text route of format version 1 is not a substitute."),
            "route.byField" when route.Field is { } name && schema.TryGetValue(name, out var field) =>
                (MatchKeys.ValueText(row.Context, field) ?? "") == route.EqualsValue,
            _ => false,
        };
}
