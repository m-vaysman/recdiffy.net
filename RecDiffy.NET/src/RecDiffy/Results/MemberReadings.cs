using RecDiffy.Rules;

namespace RecDiffy;

// What members that must share a text value hold, for the fields on which they disagree. Version 2 reads two such sides as
// different when no value on one side is a value on the other.
internal static class MemberReadings
{
    // Null when no compared text field is unknown because its members disagree. A member without a value leaves the field out:
    // a blank member might be anything.
    public static IReadOnlyDictionary<string, string[]>? Of(IReadOnlyList<ConsolidatedRow> rows, RowContext combined, DiffPlan plan)
    {
        if (rows.Count < 2)
            return null;
        var readings = plan.Steps
            .Where(step => step.Field.Type is FieldType.Symbol or FieldType.Identifier or FieldType.Text && combined.EmptyReasonOf(step.Field.Name) is EmptyReason.MembersDisagree)
            .Select(step => (step.Field.Name, Held: rows.Select(row => row.Context.Display(step.Field.Name)).ToArray()))
            .Where(item => item.Held.All(text => text is not null))
            .ToDictionary(item => item.Name, item => item.Held.OfType<string>().Distinct(StringComparer.Ordinal).ToArray(), StringComparer.Ordinal);
        return readings.Count is 0 ? null : readings;
    }
}
