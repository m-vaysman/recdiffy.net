using System.Text.Json;

namespace RecDiffy;

// The end of the profile reader. It adds what the reader found but did not report before, and it turns the raw exceptions
// of a profile of format version 2 into named profile errors with the path where the reader stopped. A profile of format
// version 1 keeps the exceptions it threw before: a test pins one of them (a repeated name with different values).
internal static class StrictReading
{
    // These are the exceptions JsonElement and the immutable dictionaries throw for a value of the wrong kind, a missing
    // member, a number that is not a whole number, and a name that appears twice in a table.
    public static bool Refuses(Exception exception, JsonElement root) =>
        exception is InvalidOperationException or ArgumentException or KeyNotFoundException or FormatException
        && root.ValueKind is JsonValueKind.Object
        && root.TryGetProperty("formatVersion", out var version)
        && version.ValueKind is JsonValueKind.Number
        && version.TryGetInt32(out var number)
        && number is 2;

    public static ProfileCompileException Refusal(Exception exception, ProfileReadLog log)
    {
        var place = log.LastOpened.Length == 0 ? "profile" : log.LastOpened;
        return new ProfileCompileException([exception switch
        {
            KeyNotFoundException => new ProfileError("MissingParameter", $"{place}: a member the reader needs is missing. {exception.Message}"),
            ArgumentException => new ProfileError(ProfileDiagnosticCodes.RepeatedMember, $"{place}: a name appears twice in one object with different values. {exception.Message}"),
            _ => new ProfileError(ProfileDiagnosticCodes.WrongType, $"{place}: the reader cannot use this value. {exception.Message}"),
        }]);
    }

    // Reports what the reader read and then did not use, so it is in the order of the text with the rest of the
    // diagnostics, and records which fields the text gave no scale. Neither changes the document the reader built.
    public static ProfileDocument Finish(ProfileDocument read, ProfileReadLog log, JsonElement root)
    {
        foreach (var note in Unused(read).Concat(Uncompared(read)))
            log.Note(note.Code, note.Path, note.Message);
        return read with
        {
            Diagnostics = log.Report(root),
            FieldsWithoutScale = WithoutScale(root),
        };
    }

    private static IEnumerable<ProfileDiagnostic> Unused(ProfileDocument read) =>
        read.Paths.SelectMany((path, pathIndex) => path.Passes
            .Select((pass, passIndex) => (Pass: pass, Path: $"paths[{pathIndex.ToInvariant()}].passes[{passIndex.ToInvariant()}].maxGroupSize"))
            .Where(entry => entry.Pass is { Pass: "match.sharedRef", MaxGroupSize: not null })
            .Select(entry => new ProfileDiagnostic(
                ProfileDiagnosticCodes.UnusedMember,
                entry.Path,
                $"{entry.Path} has no effect: a match.sharedRef pass always uses limits.maxGroupSize.")));

    private static IEnumerable<ProfileDiagnostic> Uncompared(ProfileDocument read)
    {
        var roles = read.Fields
            .GroupBy(field => field.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().Role, StringComparer.Ordinal);
        return read.Paths.SelectMany((path, pathIndex) => (path.Diff?.Fields.Keys ?? [])
            .Where(name => roles.TryGetValue(name, out var role) && role is not (FieldRole.Key or FieldRole.Economic))
            .Select(name => new ProfileDiagnostic(
                ProfileDiagnosticCodes.UncomparedField,
                $"paths[{pathIndex.ToInvariant()}].diff.fields.{name}",
                $"paths[{pathIndex.ToInvariant()}].diff.fields.{name} is for a {roles[name]} field. The engine compares only Key and Economic fields, so this entry is never used.")));
    }

    private static HashSet<string> WithoutScale(JsonElement root) =>
        root.TryGetProperty("fields", out _) && root.GetProperty("fields").ValueKind is JsonValueKind.Array
            ? root.GetProperty("fields").EnumerateArray()
                .Where(field => field.ValueKind is JsonValueKind.Object && field.TryGetProperty("scale", out _) is false && field.TryGetProperty("name", out var name) && name.ValueKind is JsonValueKind.String)
                .Select(field => field.GetProperty("name").GetString()!)
                .ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
}
