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
