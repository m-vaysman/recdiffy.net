using System.Collections.Immutable;

namespace RecDiffy.Results;

/// <summary>
/// One compared field of a matched entry that is neither a plain agreement of two established values nor already one of the
/// entry's <see cref="ResultEntry.Diffs"/>. A field with a value on one side only is a Break in the diffs, whose
/// <see cref="FieldDiff.Left"/> and <see cref="FieldDiff.Right"/> carry the reason (<see cref="CanonicalValue.Reason"/>).
/// </summary>
public sealed record FieldEvidence(FieldId Field, EvidenceState State, EmptyReason Left, EmptyReason Right)
{
    /// <summary>The attribution of an <see cref="EvidenceState.Explained"/> field. Empty otherwise.</summary>
    public AttributionId Attribution { get; init; } = new("");

    /// <summary>The root fields of an <see cref="EvidenceState.Explained"/> field. Empty otherwise.</summary>
    public ImmutableArray<string> AttributedTo { get; init; } = [];
}
