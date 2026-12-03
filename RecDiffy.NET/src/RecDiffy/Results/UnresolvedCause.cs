namespace RecDiffy.Results;

/// <summary>Why a field the engine could not settle is <see cref="FieldOutcome.Unresolved"/>.</summary>
public enum UnresolvedCause
{
    /// <summary>The field is not unresolved.</summary>
    None,

    /// <summary>A side holds no value for a reason other than a blank source cell, so the field's value is not known. <see cref="FieldDiff.Left"/> and <see cref="FieldDiff.Right"/> carry each side's reason.</summary>
    EmptyValue,

    /// <summary>The two values differ, and whether the field applies at all is not known, because the condition that decides it reads a value that is not known.</summary>
    ApplicabilityUnknown,

    /// <summary>The two values differ, and a tolerance would cover the gap, but the condition that grants the tolerance reads a value that is not known.</summary>
    ToleranceUnknown,
}
