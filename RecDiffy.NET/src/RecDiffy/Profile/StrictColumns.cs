using System.Collections.Immutable;

namespace RecDiffy;

// In a profile of format version 2 each side lists the source columns it reads. That switches SourceColumnCheck on for
// every side. A condition on a compared field is held against the left row and the right row, so a column it names has to
// be listed on both sides: SourceColumnCheck refuses a name that neither side lists, and this refuses one that only a side lists.
internal static class StrictColumns
{
    private const string MissingColumns = "MissingColumns";

    private const string UnknownColumn = "UnknownColumn";

    private static readonly string[] Sides = ["left", "right"];

    public static IEnumerable<ProfileError> Errors(ProfileDocument document) =>
        [.. Missing(document), .. Diff(document)];

    private static IEnumerable<ProfileError> Missing(ProfileDocument document) =>
        Sides
            .Where(side => document.SourceColumns.ContainsKey(side) is false)
            .Select(side => new ProfileError(
                MissingColumns,
                $"sources.{side}.columns: version 2 requires the {side} side to list every source column it reads. Write \"columns\": [\"Id\", \"Ref\"] with the names the {side} file has."));

    private static IEnumerable<ProfileError> Diff(ProfileDocument document)
    {
        var declared = document.Fields.Select(field => field.Name).ToHashSet(StringComparer.Ordinal);
        return Sides.All(document.SourceColumns.ContainsKey)
            ? document.Paths.SelectMany(path => (path.Diff?.Fields ?? ImmutableDictionary<string, FieldDiffDeclaration>.Empty)
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .SelectMany(pair => (IEnumerable<(string Where, WhenClause? When)>)
                [
                    ($"Path '{path.Id}' applicableWhen for '{pair.Key}'", pair.Value.ApplicableWhen),
                    ($"Path '{path.Id}' tolerance when for '{pair.Key}'", pair.Value.Tolerance.When),
                ]))
                .Where(site => site.When is { } clause && declared.Contains(clause.Field) is false)
                .Select(site => (site.Where, Field: site.When!.Field, Left: Listed(document, "left", site.When.Field), Right: Listed(document, "right", site.When.Field)))
                .Where(site => site.Left != site.Right)
                .Select(site => new ProfileError(
                    UnknownColumn,
                    $"{site.Where} names '{site.Field}', which is listed in sources.{(site.Left ? "left" : "right")}.columns but not in sources.{(site.Left ? "right" : "left")}.columns. A diff condition is evaluated on both rows, so both sides must list it."))
            : [];
    }

    private static bool Listed(ProfileDocument document, string side, string column) =>
        document.SourceColumns[side].Contains(column, StringComparer.Ordinal);
}
