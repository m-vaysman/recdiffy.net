using RecDiffy.Results;
using RecDiffy.Rules;

namespace RecDiffy;

// Profile format version 2 reads a compared field from what is established. A plan that is not Evidenced never enters here.
internal static partial class FieldDiffer
{
    private static FieldScore MeasureEvidence(DiffStep step, RowContext left, RowContext right, DiffPlan plan)
    {
        if (step.NotCombined)
            return new FieldScore(FieldOutcome.NotCompared, 0m, 0, ScoreBasis.NotCombined);
        var applies = TypedWhenTruth.Applies(step.ApplicableTyped, left, right);
        if (applies is Truth.No)
            return new FieldScore(FieldOutcome.NotCompared, 0m, 0, ScoreBasis.Skipped);
        var name = step.Field.Name;
        var score = (left.IsNull(name), right.IsNull(name)) switch
        {
            (false, false) => Valued(step, left, right, plan.Midpoint),
            _ => Empty(step, left, right, plan),
        };
        return applies is Truth.Unknown && score.Outcome is FieldOutcome.Break
            ? score with { Outcome = FieldOutcome.Unresolved, Basis = ScoreBasis.ApplicabilityUnknown }
            : score;
    }

    // Two blanks the sources state agree. A value against a blank the source states is a difference. Any other empty value
    // is unknown, and an unknown is not equal to anything, another unknown included. The exception is text that members
    // disagree on: whichever member is taken, no value on one side is a value on the other, so the field differs.
    private static FieldScore Empty(DiffStep step, RowContext left, RowContext right, DiffPlan plan)
    {
        var name = step.Field.Name;
        return (left.EmptyReasonOf(name), right.EmptyReasonOf(name)) switch
        {
            (EmptyReason.BlankInSource, EmptyReason.BlankInSource) => new FieldScore(FieldOutcome.Exact, 0m, 0, ScoreBasis.BothEmpty),
            (EmptyReason.BlankInSource, EmptyReason.NotEmpty) or (EmptyReason.NotEmpty, EmptyReason.BlankInSource) => new FieldScore(FieldOutcome.Break, 0m, 0),
            _ when Disjoint(Reading(step, left, plan.LeftReadings), Reading(step, right, plan.RightReadings)) => new FieldScore(FieldOutcome.Break, 0m, 0),
            _ => new FieldScore(FieldOutcome.Unresolved, 0m, 0, ScoreBasis.EmptyValue),
        };
    }

    // The values a side can be read as. A side holding a value reads as that value, and a side whose members disagree on a
    // text reads as any one of them. Anything else has no reading.
    private static string[]? Reading(DiffStep step, RowContext row, IReadOnlyDictionary<string, string[]>? readings) =>
        step.Field.Type is not (FieldType.Symbol or FieldType.Identifier or FieldType.Text) ? null
        : row.IsNull(step.Field.Name) ? readings is not null && readings.TryGetValue(step.Field.Name, out var members) ? members : null
        : row.Display(step.Field.Name) is { } text ? [text]
        : null;

    private static bool Disjoint(string[]? left, string[]? right) =>
        left is not null && right is not null && left.Intersect(right, StringComparer.Ordinal).Any() is false;

    private static UnresolvedCause CauseOf(ScoreBasis basis) => basis switch
    {
        ScoreBasis.EmptyValue => UnresolvedCause.EmptyValue,
        ScoreBasis.ApplicabilityUnknown => UnresolvedCause.ApplicabilityUnknown,
        ScoreBasis.ToleranceUnknown => UnresolvedCause.ToleranceUnknown,
        _ => UnresolvedCause.None,
    };

    // A field measured as a difference and left unresolved when the attribution's gate was closed is unresolved because an input is unknown.
    private static UnresolvedCause CauseOf(FieldScore score, FieldOutcome outcome) =>
        outcome is FieldOutcome.Unresolved && score.Outcome is not FieldOutcome.Unresolved ? UnresolvedCause.AttributionInputUnknown : CauseOf(score.Basis);

    // The gap a tolerance allows, whatever its condition says. The condition is read three-valued, by Gap.
    private static bool Allows(DiffStep step, decimal scaledLeft, decimal scaledRight, decimal delta)
    {
        if (step.Tolerance is not { } tolerance || tolerance.Kind is "Exact" or "Attributed")
            return false;
        var abs = delta < 0m ? -delta : delta;
        return tolerance.Kind switch
        {
            "Absolute" => abs <= tolerance.Absolute.GetValueOrDefault(),
            "Relative" => Relative(abs, scaledLeft, scaledRight, tolerance.Relative.GetValueOrDefault()),
            "AbsoluteOrRelative" => abs <= tolerance.Absolute.GetValueOrDefault() || Relative(abs, scaledLeft, scaledRight, tolerance.Relative.GetValueOrDefault()),
            _ => false,
        };
    }

    private static FieldScore Valued(DiffStep step, RowContext left, RowContext right, MidpointMode midpoint)
    {
        if (left.Values[step.Field.Name].Type != step.Field.Type || right.Values[step.Field.Name].Type != step.Field.Type)
            return new FieldScore(FieldOutcome.Break, 0m, 0);
        return step.Field.Type switch
        {
            FieldType.Decimal => DecimalEvidence(step, left, right, midpoint),
            FieldType.Date => DateEvidence(step, left, right),
            FieldType.Symbol => Text(left.Pool.Symbol(left.Values[step.Field.Name].Interned), right.Pool.Symbol(right.Values[step.Field.Name].Interned)),
            FieldType.Identifier => Text(left.Pool.Identifier(left.Values[step.Field.Name].Interned).Value, right.Pool.Identifier(right.Values[step.Field.Name].Interned).Value),
            FieldType.Text => Text(left.Values[step.Field.Name].Text, right.Values[step.Field.Name].Text),
            _ => new FieldScore(FieldOutcome.Break, 0m, 0),
        };
    }

    // A tolerance's condition is true, false or unknown. A gap the tolerance would allow is within it only when the condition
    // is known to hold on both sides; when it is unknown the tolerance is not used and the gap stays unresolved.
    private static FieldScore DecimalEvidence(DiffStep step, RowContext left, RowContext right, MidpointMode midpoint)
    {
        var scaledLeft = Rounding.Round(left.Values[step.Field.Name].Number, step.Field.Scale, midpoint);
        var scaledRight = Rounding.Round(right.Values[step.Field.Name].Number, step.Field.Scale, midpoint);
        Numbers.Compare(in scaledLeft, in scaledRight, out var delta);
        return delta.Number == 0m
            ? new FieldScore(FieldOutcome.Exact, 0m, 0)
            : Gap(step, left, right, Allows(step, scaledLeft, scaledRight, delta.Number), delta.Number, 0);
    }

    private static FieldScore DateEvidence(DiffStep step, RowContext left, RowContext right)
    {
        var scaledLeft = left.Values[step.Field.Name].Date;
        var scaledRight = right.Values[step.Field.Name].Date;
        Dates.Compare(in scaledLeft, in scaledRight, out var delta);
        var allowed = step.Tolerance is { Kind: "Days", Days: { } days } ? days : 0;
        return delta.Days == 0
            ? new FieldScore(FieldOutcome.Exact, 0m, 0)
            : Gap(step, left, right, Math.Abs(delta.Days) <= allowed, 0m, delta.Days);
    }

    private static FieldScore Gap(DiffStep step, RowContext left, RowContext right, bool allowed, decimal number, int days) =>
        (allowed, step.Tolerance is not null ? TypedWhenTruth.Grants(step.ToleranceTyped, left, right) : Truth.No) switch
        {
            (true, Truth.Yes) => new FieldScore(FieldOutcome.WithinTolerance, number, days),
            (true, Truth.Unknown) => new FieldScore(FieldOutcome.Unresolved, number, days, ScoreBasis.ToleranceUnknown),
            _ => new FieldScore(FieldOutcome.Break, number, days),
        };
}
