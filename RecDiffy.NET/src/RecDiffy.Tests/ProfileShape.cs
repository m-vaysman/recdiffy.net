using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace RecDiffy.Tests;

// A document's structure as text: every member, lists in order, dictionaries by key. Two documents are structurally
// equal when their shapes are equal. The records hold collections, which record equality compares by reference.
internal static class ProfileShape
{
    public static string Of(ProfileDocument document) => string.Join('\n', Lines(document));

    private static IEnumerable<string> Lines(ProfileDocument document)
    {
        yield return $"formatVersion={document.FormatVersion}";
        yield return $"profileId={document.ProfileId}";
        yield return $"version={document.Version}";
        yield return $"midpoint={document.Midpoint}";
        yield return $"limits={document.Limits.MaxGroupSize},{document.Limits.MaxBlockItems},{document.Limits.MaxTargetsPerComponent},{document.Limits.MaxNodesPerTarget}";
        foreach (var (side, key) in Sorted(document.SourceKeys))
            yield return $"sources[{side}].rowKey={key}";
        foreach (var (field, index) in document.Fields.Select((field, index) => (field, index)))
            yield return $"fields[{index}]={field.Name}|{field.Type}|{field.Role}|{field.Scale}";
        foreach (var (side, phases) in Sorted(document.Normalization))
        {
            yield return $"normalization[{side}]";
            foreach (var line in Rules($"normalization[{side}].identify", phases.Identify)
                .Concat(Rules($"normalization[{side}].parse", phases.Parse))
                .Concat(Rules($"normalization[{side}].derive", phases.Derive))
                .Concat(Rules($"normalization[{side}].validate", phases.Validate)))
                yield return line;
        }

        foreach (var (side, plan) in Sorted(document.Consolidation))
        {
            yield return $"consolidation[{side}]";
            if (plan.Lifecycle is { } life)
                yield return $"consolidation[{side}].lifecycle={life.ActionField}|{life.TargetField}|{life.ScopeField}|{life.CorrPointsAt}";
            foreach (var (package, index) in plan.Packages.Select((package, index) => (package, index)))
            {
                yield return $"consolidation[{side}].packages[{index}]={package.LinkField}|{package.RoleField}|{List(package.RequiredRoles)}";
                foreach (var aggregate in package.Aggregates)
                    yield return $"consolidation[{side}].packages[{index}].aggregate={aggregate.Field}|{aggregate.Kind}|{aggregate.Role ?? "<null>"}|{aggregate.OtherRole ?? "<null>"}";
            }
        }

        foreach (var (path, index) in document.Paths.Select((path, index) => (path, index)))
        {
            yield return $"paths[{index}]={path.Id}|{path.Route.Rule}|{path.Route.Field ?? "<null>"}|{path.Route.EqualsValue ?? "<null>"}|diff={(path.Diff is null ? "<null>" : "present")}";
            foreach (var pass in path.Passes)
                yield return $"paths[{index}].pass={pass.Id}|{pass.Pass}|key={List(pass.Key)}|block={List(pass.Block)}|conserve={List(pass.Conserve)}|many={pass.Many ?? "<null>"}|max={pass.MaxGroupSize?.ToString(CultureInfo.InvariantCulture) ?? "<null>"}";
            foreach (var (field, diff) in Sorted(path.Diff?.Fields ?? new Dictionary<string, FieldDiffDeclaration>(StringComparer.Ordinal)))
            {
                var tolerance = diff.Tolerance;
                yield return $"paths[{index}].diff[{field}]={tolerance.Kind}|abs={Number(tolerance.Absolute)}|rel={Number(tolerance.Relative)}|days={tolerance.Days?.ToString(CultureInfo.InvariantCulture) ?? "<null>"}|tolAttr={tolerance.Attributed ?? "<null>"}|tolWhen={When(tolerance.When)}|attr={diff.Attributed ?? "<null>"}|applicable={When(diff.ApplicableWhen)}";
            }
        }
    }

    private static IEnumerable<string> Rules(string prefix, IReadOnlyList<RuleCall> rules) =>
        rules.SelectMany((rule, index) => (IEnumerable<string>)
        [
            $"{prefix}[{index}]={rule.Rule}|when={When(rule.When)}",
            .. Sorted(rule.Strings).Select(pair => $"{prefix}[{index}].string[{pair.Key}]={pair.Value}"),
            .. Sorted(rule.Lists).Select(pair => $"{prefix}[{index}].list[{pair.Key}]={List(pair.Value)}"),
            .. Sorted(rule.Maps).Select(pair => $"{prefix}[{index}].map[{pair.Key}]={string.Join(",", Sorted(pair.Value).Select(entry => $"{entry.Key}=>{entry.Value}"))}"),
        ]);

    private static string When(WhenClause? when) =>
        when is null ? "<null>" : $"{when.Field}|eq={when.EqualsValue ?? "<null>"}|ne={when.NotEquals ?? "<null>"}|in={(when.In is null ? "<null>" : List(when.In))}";

    // Scale is part of the value: 1.20 and 1.2 hash differently.
    private static string Number(decimal? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "<null>";

    private static string List(IReadOnlyList<string> values) =>
        new StringBuilder("[").AppendJoin(",", values.Select(value => $"<{value}>")).Append(']').ToString();

    private static IEnumerable<KeyValuePair<string, TValue>> Sorted<TValue>(IReadOnlyDictionary<string, TValue> pairs) =>
        pairs.OrderBy(pair => pair.Key, StringComparer.Ordinal);
}
