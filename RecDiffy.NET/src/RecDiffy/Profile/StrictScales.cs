namespace RecDiffy;

// In a profile of format version 2, a number that is compared states how many decimal places it keeps. Version 1 reads a
// missing scale as 0, so every value of that field is rounded to a whole number before it is compared.
internal static class StrictScales
{
    private const string MissingScale = "MissingScale";

    public static IEnumerable<ProfileError> Errors(ProfileDocument document)
    {
        var conserved = document.Paths
            .SelectMany(path => path.Passes)
            .SelectMany(pass => pass.Conserve)
            .ToHashSet(StringComparer.Ordinal);
        return document.Fields
            .Select((field, index) => (Field: field, Path: $"fields[{index.ToInvariant()}]"))
            .Where(entry => entry.Field.Type is FieldType.Decimal && document.FieldsWithoutScale.Contains(entry.Field.Name))
            .Where(entry => entry.Field.Role is FieldRole.Key or FieldRole.Economic || conserved.Contains(entry.Field.Name))
            .Select(entry => new ProfileError(
                MissingScale,
                $"{entry.Path}.scale: {entry.Field.Role} field '{entry.Field.Name}' is a Decimal that is {Why(entry.Field)} and declares no scale. Write \"scale\": N. Version 2 does not read a missing scale as 0."));
    }

    private static string Why(FieldDeclaration field) =>
        field.Role is FieldRole.Key or FieldRole.Economic ? "compared" : "conserved by a group pass";
}
