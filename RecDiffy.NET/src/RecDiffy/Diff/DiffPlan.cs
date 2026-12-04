using System.Collections.Immutable;
using System.Globalization;
using RecDiffy.Results;
using RecDiffy.Rules;

namespace RecDiffy;

internal sealed class DiffPlan
{
    public required DiffStep[] Steps { get; init; }

    public required MidpointMode Midpoint { get; init; }

    // Resolved once per run from the profile's format version. Version 1 reads a field as it always has.
    public bool Evidenced { get; init; }

    // Version 2, per entry: what members that disagree on a text hold, on each side.
    public IReadOnlyDictionary<string, string[]>? LeftReadings { get; init; }

    public IReadOnlyDictionary<string, string[]>? RightReadings { get; init; }

    public DiffPlan ForEntry(DiffStep[] steps, IReadOnlyDictionary<string, string[]>? left, IReadOnlyDictionary<string, string[]>? right) => new()
    {
        Steps = steps,
        Midpoint = Midpoint,
        Evidenced = Evidenced,
        LeftReadings = left,
        RightReadings = right,
    };

    public static DiffPlan From(PathDeclaration path, IReadOnlyList<FieldDeclaration> fields, MidpointMode midpoint) =>
        From(path, fields, midpoint, AttributionRegistry.Empty);

    public static DiffPlan From(PathDeclaration path, IReadOnlyList<FieldDeclaration> fields, MidpointMode midpoint, AttributionRegistry attributions) =>
        From(path, fields, midpoint, attributions, false);

    public static DiffPlan From(PathDeclaration path, IReadOnlyList<FieldDeclaration> fields, MidpointMode midpoint, AttributionRegistry attributions, bool evidenced) =>
        From(path, fields, midpoint, attributions, evidenced, null);

    // reads is the path's entry in the compiled read contract. A version 2 plan reads each condition as it fixes it.
    public static DiffPlan From(PathDeclaration path, IReadOnlyList<FieldDeclaration> fields, MidpointMode midpoint, AttributionRegistry attributions, bool evidenced, PathReads? reads) => new()
    {
        Midpoint = midpoint,
        Evidenced = evidenced,
        Steps = [.. fields
            .Where(field => field.Role is FieldRole.Key or FieldRole.Economic)
            .Select(field => Step(field, fields, path, attributions, evidenced ? (fields, reads) : null))],
    };

    private static DiffStep Step(FieldDeclaration field, IReadOnlyList<FieldDeclaration> declaredFields, PathDeclaration path, AttributionRegistry attributions, (IReadOnlyList<FieldDeclaration> Fields, PathReads? Reads)? typing)
    {
        var declared = path.Diff?.Fields.TryGetValue(field.Name, out var diff) == true ? diff : null;
        var attribution = declared?.Attributed ?? declared?.Tolerance.Attributed;
        var compared = typing?.Reads?.Compared.GetValueOrDefault(field.Name);
        var inputs = attributions.InputsOf(attribution);
        var formula = attributions.Find(attribution);
        return new DiffStep(field, declared?.Tolerance, attribution, formula, declared?.ApplicableWhen, Combine: declared?.Combine)
        {
            FormatOne = typing is null && formula is IFormatOneAttribution released ? released.FormatOne : null,
            Inputs = inputs,
            Undeclared = inputs is null ? [] : [.. inputs.Inputs.Where(input => declaredFields.All(declared => !string.Equals(declared.Name, input.Field, StringComparison.Ordinal)))],
            ApplicableTyped = typing is { } applicable ? compared?.ApplicableTyped ?? Typed(declared?.ApplicableWhen, applicable.Fields) : null,
            ToleranceTyped = typing is { } granting ? compared?.ToleranceTyped ?? Typed(declared?.Tolerance.When, granting.Fields) : null,
        };
    }

    private static TypedWhen? Typed(WhenClause? when, IReadOnlyList<FieldDeclaration> fields) =>
        when is null ? null : TypedWhen.FromSchema(when, fields);
}
