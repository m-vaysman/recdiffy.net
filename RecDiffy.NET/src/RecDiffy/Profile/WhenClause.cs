using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace RecDiffy;

public sealed record WhenClause(string Field, string? EqualsValue, string? NotEquals, IReadOnlyList<string>? In)
{
    /// <summary>Format version 2 only: which operands the profile wrote as JSON numbers, and their values. A number operand's text in <see cref="EqualsValue"/>, <see cref="NotEquals"/> or <see cref="In"/> is its invariant decimal text, so 100 and 100.00 are one operand. Null when every operand is text, and always null in any other format version.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WhenNumbers? Numbers { get; init; }

    // Different fields are never exclusive, and an in list is never exclusive.
    // Equals and not-equals exclude each other only when they name the same text.
    public static bool MutuallyExclusive(WhenClause? left, WhenClause? right) => (left, right) switch
    {
        (null, _) or (_, null) => false,
        var (first, second) when first.Field != second.Field => false,
        ({ EqualsValue: { } leftEquals }, { EqualsValue: { } rightEquals }) => leftEquals != rightEquals,
        ({ EqualsValue: { } leftEquals }, { NotEquals: { } rightNot }) => leftEquals == rightNot,
        ({ NotEquals: { } leftNot }, { EqualsValue: { } rightEquals }) => leftNot == rightEquals,
        _ => false,
    };
}
