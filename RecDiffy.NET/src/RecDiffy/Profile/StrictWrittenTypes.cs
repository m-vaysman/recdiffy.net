using RecDiffy.Rules;

namespace RecDiffy;

// In a profile of format version 2, a rule that declares the type it writes may only write a field of that type. Version 1
// lets the rule run and break row by row, because a value of the wrong type never equals the other side's.
internal static class StrictWrittenTypes
{
    private const string RuleWritesWrongType = "RuleWritesWrongType";

    public static IEnumerable<ProfileError> Errors(string position, INormalizationRule rule, RuleDeclaration declaration, FieldSchema schema) =>
        declaration.Writes.IsDefaultOrEmpty
            ? []
            : rule.Writes
                .Select(write => schema.TryGet(write.Name, out var field) ? field : null)
                .OfType<FieldDeclaration>()
                .Where(field => declaration.Writes.Contains(field.Type) is false)
                .Select(field => new ProfileError(
                    RuleWritesWrongType,
                    $"{position}: {rule.RuleId} writes {declaration.Writes.Select(type => type.ToString()).Aggregate((first, second) => $"{first} or {second}")} values, and '{field.Name}' is declared {field.Type}. Declare the field with the type the rule writes, or write a different field."));
}
