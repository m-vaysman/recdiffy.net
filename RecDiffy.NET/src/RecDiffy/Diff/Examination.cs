using System.Collections.Immutable;
using System.Globalization;
using RecDiffy.Results;
using RecDiffy.Rules;

namespace RecDiffy;

// What comparing one pair found: the differences, the compared fields that are not plain agreements, and how many fields were measured.
internal readonly record struct Examination(FieldDiff[] Diffs, ImmutableArray<FieldEvidence> Evidence, int Measured)
{
    // Version 2: the measured fields that are not equal by construction. Those the committing pass matched on establish identity and are no comparison.
    public int Substantive { get; init; }
}
