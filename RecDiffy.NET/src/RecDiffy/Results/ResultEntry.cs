using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy.Results;

public sealed record ResultEntry(
    GroupId Id,
    string PathId,
    Alignment Alignment,
    Composition Composition,
    FieldOutcome Outcome,
    ImmutableArray<SourceRef> Left,
    ImmutableArray<SourceRef> Right,
    ImmutableArray<FieldDiff> Diffs,
    Explanation Explanation)
{
    /// <summary>How many fields the entry's path compares. Zero for an entry that is not matched.</summary>
    public int FieldsCompared { get; init; }

    /// <summary>How many of those fields were measured: the compared fields less those skipped by an <c>applicableWhen</c> condition.</summary>
    public int FieldsMeasured { get; init; }

    /// <summary>The compared fields that are not a plain agreement of two established values and are not in <see cref="Diffs"/>. Empty when every field plainly agrees.</summary>
    public ImmutableArray<FieldEvidence> Evidence { get; init; } = [];
}
