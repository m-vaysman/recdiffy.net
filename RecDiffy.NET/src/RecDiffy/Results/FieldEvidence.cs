using System.Collections.Immutable;

namespace RecDiffy.Results;

/// <summary>Why a compared field of a matched entry is not a plain agreement of two established values.</summary>
public enum EvidenceState
{
    /// <summary>Both sides are empty, and the source cell was blank on both.</summary>
    BlankOnBoth,

    /// <summary>Both sides are empty, and at least one of them for a reason other than a blank source cell.</summary>
    UnknownOnBoth,

    /// <summary>The field's <c>applicableWhen</c> condition did not hold, so the field was not measured.</summary>
    SkippedByCondition,

    /// <summary>An attribution accounted for a measured difference, so the field is not among the entry's differences. <see cref="FieldEvidence.Attribution"/> names it and <see cref="FieldEvidence.AttributedTo"/> its roots.</summary>
    Explained,

    /// <summary>Profile format version 2 only. The entry combines several rows on a side, and the profile declares <c>"combine": "none"</c> for this field (version 2 refuses a compared decimal with no declared way to combine), so it was left out of the comparison. Nothing is claimed about it.</summary>
    NotCombined,
}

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
