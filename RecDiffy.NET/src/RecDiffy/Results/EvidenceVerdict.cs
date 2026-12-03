using RecDiffy.Results;

namespace RecDiffy;

// Profile format version 2: an entry's outcome is read from its fields. One established difference settles the entry whatever
// the unknowns turn out to be, so Break outranks Unresolved. Exact needs a comparison that was owed and made: substantive
// counts the measured fields that are not equal by construction.
internal static class EvidenceVerdict
{
    public static FieldOutcome Of(IReadOnlyList<FieldDiff> diffs, int substantive) =>
        diffs.Any(diff => diff.Outcome is FieldOutcome.Break) ? FieldOutcome.Break
        : diffs.Any(diff => diff.Outcome is FieldOutcome.Unresolved) ? FieldOutcome.Unresolved
        : substantive is 0 && diffs.Count is 0 ? FieldOutcome.NothingCompared
        : diffs.Any(diff => diff.Outcome is FieldOutcome.WithinTolerance) ? FieldOutcome.WithinTolerance
        : FieldOutcome.Exact;
}
