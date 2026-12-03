using System.Collections.Immutable;

namespace RecDiffy;

// A side that declares sources.<side>.columns lists every source column it reads. A name read from the source that is
// neither a declared field nor listed is a defect in the profile, not an empty cell at run time.
internal static class SourceColumnCheck
{
    private const string UnknownColumn = "UnknownColumn";

    private static readonly string[] Sides = ["left", "right"];

    // Every rule's from is a column. These rules read more columns, through WhenMatcher.Text or the row's raw cells.
    private static readonly ImmutableDictionary<string, string[]> ColumnParameters =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["side.resolve"] = ["code", "quantity", "perspective"],
            ["cash.toPerspective"] = ["perspective"],
        }.ToImmutableDictionary(StringComparer.Ordinal);

    public static IEnumerable<ProfileError> Validate(ProfileDocument document)
    {
        var declared = document.Fields.Select(field => field.Name).ToHashSet(StringComparer.Ordinal);
        var declaring = document.SourceColumns.OrderBy(pair => pair.Key, StringComparer.Ordinal).ToArray();
        return
        [
            .. declaring.SelectMany(pair => Entries(pair.Key, pair.Value)),
            .. declaring.SelectMany(pair => SideReads(document, pair.Key, pair.Value, declared)),
            .. DiffReads(document, declared),
        ];
    }

    private static IEnumerable<ProfileError> Entries(string side, IReadOnlyList<string> columns) =>
    [
        .. columns
            .Select((name, index) => (name, index))
            .Where(entry => string.IsNullOrWhiteSpace(entry.name))
            .Select(entry => new ProfileError("InvalidParameter", $"sources.{side}.columns[{entry.index.ToInvariant()}] is blank.")),
        .. columns
            .Where(name => string.IsNullOrWhiteSpace(name) is false)
            .GroupBy(name => name, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => new ProfileError("InvalidParameter", $"sources.{side}.columns lists '{group.Key}' more than once.")),
    ];

    private static IEnumerable<ProfileError> SideReads(ProfileDocument document, string side, IReadOnlyList<string> columns, IReadOnlySet<string> declared)
    {
        var listed = columns.ToHashSet(StringComparer.Ordinal);
        return Reads(document, side)
            .Where(read => declared.Contains(read.Name) is false && listed.Contains(read.Name) is false)
            .Select(read => new ProfileError(
                UnknownColumn,
                $"{read.Location} names '{read.Name}' on the {side} side, which is neither a declared field nor a column listed in sources.{side}.columns."));
    }

    private static IEnumerable<(string Name, string Location)> Reads(ProfileDocument document, string side)
    {
        var rowKey = document.SourceKeys.TryGetValue(side, out var key) && key.Length > 0
            ? [(key, $"sources.{side}.rowKey")]
            : Array.Empty<(string, string)>();
        var rules = document.Normalization.TryGetValue(side, out var normalization)
            ? ProfileValidation.Phases(normalization)
                .SelectMany(phase => phase.Calls.SelectMany((call, index) => CallReads($"normalization.{side}.{phase.Phase}[{index.ToInvariant()}]", call)))
            : [];
        return [.. rowKey, .. rules];
    }

    // The parameters of a rule call that name a source column, with the column each names.
    internal static IEnumerable<(string Parameter, string Column)> ColumnReferences(RuleCall call)
    {
        string[] names = ["from", .. ColumnParameters.GetValueOrDefault(call.Rule) ?? []];
        return names
            .Distinct(StringComparer.Ordinal)
            .Where(call.Strings.ContainsKey)
            .Select(name => (name, call.Strings[name]));
    }

    private static IEnumerable<(string Name, string Location)> CallReads(string location, RuleCall call)
    {
        var columns = ColumnReferences(call).Select(reference => (reference.Column, $"{location}.{reference.Parameter}"));
        var when = call.When is { } condition
            ? [(condition.Field, $"{location}.when.field")]
            : Array.Empty<(string, string)>();
        return [.. columns, .. when];
    }

    // A diff condition is held against the left row and the right row (FieldDiffer.Measure and Holds), so it can read
    // either side's raw column. The check runs only when both sides declare columns: with one side silent, a name that
    // the other lacks could still be on the silent side. Then the name must be on at least one side's list.
    private static IEnumerable<ProfileError> DiffReads(ProfileDocument document, IReadOnlySet<string> declared) =>
        Sides.All(document.SourceColumns.ContainsKey)
            ? document.Paths.SelectMany(path => (path.Diff?.Fields ?? ImmutableDictionary<string, FieldDiffDeclaration>.Empty)
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .SelectMany(pair => (IEnumerable<(string Where, WhenClause? When)>)
                [
                    ($"Path '{path.Id}' applicableWhen for '{pair.Key}'", pair.Value.ApplicableWhen),
                    ($"Path '{path.Id}' tolerance when for '{pair.Key}'", pair.Value.Tolerance.When),
                ]))
                .Where(site => site.When is { } clause
                    && declared.Contains(clause.Field) is false
                    && Sides.All(side => document.SourceColumns[side].Contains(clause.Field, StringComparer.Ordinal) is false))
                .Select(site => new ProfileError(
                    UnknownColumn,
                    $"{site.Where} names '{site.When!.Field}' on the left and right sides, which is neither a declared field nor a column listed in sources.left.columns or sources.right.columns."))
            : [];
}
