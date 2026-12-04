using System.Collections.Immutable;

namespace RecDiffy.Rules;

// When two empty writes meet in one field, the field keeps the less favourable reason. A stated blank is the most favourable,
// because two stated blanks agree. Every other reason is an unknown, and they are ordered so that the result does not depend on
// which write came first. Cell equality ignores the reason, so without this rule the reason of the first write would stay.
internal static class EmptyReasonPrecedence
{
    public static EmptyReason LessFavourable(EmptyReason held, EmptyReason written) =>
        Rank(written) > Rank(held) ? written : held;

    // The cell a write leaves when the field already holds an empty cell: the new cell, with the reason that wins.
    public static ImmutableDictionary<string, CanonicalCell> Place(ImmutableDictionary<string, CanonicalCell> values, string field, CanonicalCell written) =>
        values.TryGetValue(field, out var held) && held.IsNull && written.IsNull
            ? Replace(values, field, written with { Reason = LessFavourable(held.Reason, written.Reason) }, held)
            : values.SetItem(field, written);

    // SetItem keeps the old cell when the new one is equal, and equality ignores the reason. A cell whose reason changes is removed first.
    private static ImmutableDictionary<string, CanonicalCell> Replace(ImmutableDictionary<string, CanonicalCell> values, string field, CanonicalCell winner, CanonicalCell held) =>
        winner.Reason == held.Reason ? values.SetItem(field, winner) : values.Remove(field).Add(field, winner);

    private static int Rank(EmptyReason reason) =>
        reason switch
        {
            EmptyReason.BlankInSource => 1,
            EmptyReason.NotEmpty or EmptyReason.NeverWritten => 2,
            EmptyReason.ErasedByRule => 3,
            EmptyReason.Unreadable => 4,
            EmptyReason.ColumnAbsent => 5,
            EmptyReason.ConditionUnknown => 6,
            EmptyReason.MembersDisagree => 7,
            EmptyReason.IncompleteSum => 8,
            EmptyReason.Overflow => 9,
            _ => 10,
        };
}
