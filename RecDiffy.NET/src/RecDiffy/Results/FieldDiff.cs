using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy.Results;

public readonly record struct FieldDiff(
    FieldId Field,
    FieldOutcome Outcome,
    CanonicalValue Left,
    CanonicalValue Right,
    Delta Delta,
    ToleranceId Tolerance,
    AttributionId Attribution,
    ImmutableArray<string> AttributedTo)
{
    /// <summary>Why the field is <see cref="FieldOutcome.Unresolved"/>. <see cref="UnresolvedCause.None"/> for any other outcome.</summary>
    public UnresolvedCause Cause { get; init; }
}
