namespace RecDiffy.Results;

/// <summary>
/// What one path did with one compared field, counted over the path's matched entries. The counts add up:
/// <c>Pairs = PlainAgreements + BlankOnBoth + UnknownOnBoth + SkippedByCondition + Explained + WithinTolerance + Breaks</c>.
/// </summary>
/// <param name="PathId">The path.</param>
/// <param name="Field">The compared field.</param>
/// <param name="Pairs">The matched entries on the path.</param>
/// <param name="Measured">The pairs in which the field was measured: <c>Pairs - SkippedByCondition</c>.</param>
/// <param name="PlainAgreements">Two established values that agree exactly.</param>
/// <param name="BlankOnBoth">Both sides blank in the source. See <see cref="EvidenceState.BlankOnBoth"/>.</param>
/// <param name="UnknownOnBoth">Both sides empty, at least one for a reason other than a blank source cell.</param>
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
    int Breaks);
