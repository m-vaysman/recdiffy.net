namespace RecDiffy.Results;

/// <summary>
/// What one path did with one compared field, counted over the path's matched entries. The counts add up:
/// <c>Pairs = PlainAgreements + BlankOnBoth + UnknownOnBoth + SkippedByCondition + NotCombined + Explained + WithinTolerance + Breaks + Unresolved</c>.
/// </summary>
/// <param name="PathId">The path.</param>
/// <param name="Field">The compared field.</param>
/// <param name="Pairs">The matched entries on the path.</param>
/// <param name="Measured">The pairs in which the field was measured: <c>Pairs - SkippedByCondition - NotCombined</c>.</param>
/// <param name="PlainAgreements">Two established values that agree exactly.</param>
/// <param name="BlankOnBoth">Both sides blank in the source. See <see cref="EvidenceState.BlankOnBoth"/>.</param>
/// <param name="UnknownOnBoth">Both sides empty, at least one for a reason other than a blank source cell. Format version 1 only: version 2 counts such a field in <see cref="Unresolved"/>.</param>
/// <param name="SkippedByCondition">The field's <c>applicableWhen</c> did not hold.</param>
/// <param name="Explained">An attribution accounted for a measured difference and settled the field as agreeing.</param>
/// <param name="WithinTolerance">The field is among the entry's differences, within its tolerance.</param>
/// <param name="Breaks">The field is among the entry's differences, as a break. That includes a value against an empty side.</param>
public sealed record FieldCoverage(
    string PathId,
    string Field,
    int Pairs,
    int Measured,
    int PlainAgreements,
    int BlankOnBoth,
    int UnknownOnBoth,
    int SkippedByCondition,
    int Explained,
    int WithinTolerance,
    int Breaks)
{
    /// <summary>The field is among the entry's differences as <see cref="FieldOutcome.Unresolved"/>. Format version 2 only; zero under version 1.</summary>
    public int Unresolved { get; init; }

    /// <summary>The field was left out because the entry combines rows and the profile declares <c>"combine": "none"</c> for it. Format version 2 only; zero under version 1. See <see cref="EvidenceState.NotCombined"/>. Not counted in <see cref="Measured"/>.</summary>
    public int NotCombined { get; init; }
}
