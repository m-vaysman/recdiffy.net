using System.Collections.Immutable;
using System.Globalization;
using RecDiffy.Results;
using RecDiffy.Rules;

namespace RecDiffy;

internal sealed class DiffPlan
{
    public required DiffStep[] Steps { get; init; }

    public required MidpointMode Midpoint { get; init; }

    // Resolved once per run from the profile's format version. Version 1 reads a field as it always has.
    public bool Evidenced { get; init; }

    // Version 2, per entry: what members that disagree on a text hold, on each side.
    public IReadOnlyDictionary<string, string[]>? LeftReadings { get; init; }

    public IReadOnlyDictionary<string, string[]>? RightReadings { get; init; }

    public DiffPlan ForEntry(DiffStep[] steps, IReadOnlyDictionary<string, string[]>? left, IReadOnlyDictionary<string, string[]>? right) => new()
    {
        Steps = steps,
        Midpoint = Midpoint,
        Evidenced = Evidenced,
        LeftReadings = left,
        RightReadings = right,
    };

    public static DiffPlan From(PathDeclaration path, IReadOnlyList<FieldDeclaration> fields, MidpointMode midpoint) =>
        From(path, fields, midpoint, AttributionRegistry.Empty);

    public static DiffPlan From(PathDeclaration path, IReadOnlyList<FieldDeclaration> fields, MidpointMode midpoint, AttributionRegistry attributions) =>
        From(path, fields, midpoint, attributions, false);

    public static DiffPlan From(PathDeclaration path, IReadOnlyList<FieldDeclaration> fields, MidpointMode midpoint, AttributionRegistry attributions, bool evidenced) =>
        From(path, fields, midpoint, attributions, evidenced, null);

    // reads is the path's entry in the compiled read contract. A version 2 plan reads each condition as it fixes it.
    public static DiffPlan From(PathDeclaration path, IReadOnlyList<FieldDeclaration> fields, MidpointMode midpoint, AttributionRegistry attributions, bool evidenced, PathReads? reads) => new()
    {
        Midpoint = midpoint,
        Evidenced = evidenced,
        Steps = [.. fields
            .Where(field => field.Role is FieldRole.Key or FieldRole.Economic)
            .Select(field => Step(field, fields, path, attributions, evidenced ? (fields, reads) : null))],
    };

    private static DiffStep Step(FieldDeclaration field, IReadOnlyList<FieldDeclaration> declaredFields, PathDeclaration path, AttributionRegistry attributions, (IReadOnlyList<FieldDeclaration> Fields, PathReads? Reads)? typing)
    {
        var declared = path.Diff?.Fields.TryGetValue(field.Name, out var diff) == true ? diff : null;
        var attribution = declared?.Attributed ?? declared?.Tolerance.Attributed;
        var compared = typing?.Reads?.Compared.GetValueOrDefault(field.Name);
        var inputs = attributions.InputsOf(attribution);
        var formula = attributions.Find(attribution);
        return new DiffStep(field, declared?.Tolerance, attribution, formula, declared?.ApplicableWhen, Combine: declared?.Combine)
        {
            FormatOne = typing is null && formula is IFormatOneAttribution released ? released.FormatOne : null,
            Inputs = inputs,
            Undeclared = inputs is null ? [] : [.. inputs.Inputs.Where(input => declaredFields.All(declared => !string.Equals(declared.Name, input.Field, StringComparison.Ordinal)))],
            ApplicableTyped = typing is { } applicable ? compared?.ApplicableTyped ?? Typed(declared?.ApplicableWhen, applicable.Fields) : null,
            ToleranceTyped = typing is { } granting ? compared?.ToleranceTyped ?? Typed(declared?.Tolerance.When, granting.Fields) : null,
        };
    }

    private static TypedWhen? Typed(WhenClause? when, IReadOnlyList<FieldDeclaration> fields) =>
        when is null ? null : TypedWhen.FromSchema(when, fields);
}

internal sealed record DiffStep(FieldDeclaration Field, ToleranceDeclaration? Tolerance, string? Attribution, IAttribution? Formula, WhenClause? ApplicableWhen, bool ByConstruction = false, bool NotCombined = false, string? Combine = null, bool ConserveTolerance = false)
{
    // Profile format version 2: ApplicableWhen and the tolerance's When as the run reads them, with their subject and operands fixed. Null when there is none, and in format version 1.
    public TypedWhen? ApplicableTyped { get; init; }

    public TypedWhen? ToleranceTyped { get; init; }

    // Format version 1: the attribution as it explained a difference before the read contract. Null when it did not change, and in format version 2.
    public IAttribution? FormatOne { get; init; }

    // What the attribution named for this field reads, as it declares. Null when it declares none, or there is no attribution.
    public AttributionInputs? Inputs { get; init; }

    // The inputs the profile does not declare as fields. They are not part of the reconciliation, and the attribution reads them as blank.
    public ImmutableArray<AttributionInput> Undeclared { get; init; } = [];
}

// What comparing one pair found: the differences, the compared fields that are not plain agreements, and how many fields were measured.
internal readonly record struct Examination(FieldDiff[] Diffs, ImmutableArray<FieldEvidence> Evidence, int Measured)
{
    // Version 2: the measured fields that are not equal by construction. Those the committing pass matched on establish identity and are no comparison.
    public int Substantive { get; init; }
}

internal static partial class FieldDiffer
{
    private static readonly DecimalComparer Numbers = default;
    private static readonly DateComparer Dates = default;

    public static FieldDiff[] Compare(RowContext left, RowContext right, DiffPlan plan) => Examine(left, right, plan, false).Diffs;

    // The scan calls Measure, not Finish. Finishing an attribution here would read unmeasured sibling scores as NotCompared.
    // When every field agrees, nothing is allocated unless a field is empty on both sides or skipped by its condition.
    public static Examination Examine(RowContext left, RowContext right, DiffPlan plan) => Examine(left, right, plan, true);

    // The plan decides once per call which scan runs. A version 1 plan runs the scan below, which reads a field as it always has.
    private static Examination Examine(RowContext left, RowContext right, DiffPlan plan, bool collectEvidence) =>
        plan.Evidenced ? ExamineEvidence(left, right, plan, collectEvidence) : ExamineExact(left, right, plan, collectEvidence);

    // Without collectEvidence the scan allocates nothing for a pair that agrees, whatever its fields' conditions say.
    private static Examination ExamineExact(RowContext left, RowContext right, DiffPlan plan, bool collectEvidence)
    {
        List<FieldEvidence>? evidence = null;
        var measured = 0;
        for (var index = 0; index < plan.Steps.Length; index++)
        {
            var score = Measure(plan.Steps[index], left, right, plan.Midpoint);
            if (score.Outcome is not FieldOutcome.Exact and not FieldOutcome.NotCompared)
                return Materialize(left, right, plan, collectEvidence);
            if (collectEvidence is false)
                continue;
            if (score.Basis is ScoreBasis.Skipped)
            {
                (evidence ??= []).Add(Evidence(plan.Steps[index], score, left, right));
                continue;
            }

            measured++;
            if (score.Basis is ScoreBasis.BothEmpty)
                (evidence ??= []).Add(Evidence(plan.Steps[index], score, left, right));
        }

        return new Examination(Array.Empty<FieldDiff>(), evidence is null ? [] : [.. evidence], measured);
    }

    // Version 2: the scan also counts the fields that are not equal by construction, and leaves out the fields not combined.
    private static Examination ExamineEvidence(RowContext left, RowContext right, DiffPlan plan, bool collectEvidence)
    {
        List<FieldEvidence>? evidence = null;
        var measured = 0;
        var substantive = 0;
        for (var index = 0; index < plan.Steps.Length; index++)
        {
            var score = MeasureEvidence(plan.Steps[index], left, right, plan);
            if (score.Outcome is not FieldOutcome.Exact and not FieldOutcome.NotCompared)
                return Materialize(left, right, plan, collectEvidence);
            if (collectEvidence is false)
                continue;
            if (score.Basis is ScoreBasis.Skipped or ScoreBasis.NotCombined)
            {
                (evidence ??= []).Add(Evidence(plan.Steps[index], score, left, right));
                continue;
            }

            measured++;
            substantive += plan.Steps[index].ByConstruction ? 0 : 1;
            if (score.Basis is ScoreBasis.BothEmpty)
                (evidence ??= []).Add(Evidence(plan.Steps[index], score, left, right));
        }

        return new Examination(Array.Empty<FieldDiff>(), evidence is null ? [] : [.. evidence], measured) { Substantive = substantive };
    }

    private static FieldEvidence Evidence(DiffStep step, FieldScore score, RowContext left, RowContext right)
    {
        var leftReason = left.EmptyReasonOf(step.Field.Name);
        var rightReason = right.EmptyReasonOf(step.Field.Name);
        var state = score.Basis switch
        {
            ScoreBasis.Skipped => EvidenceState.SkippedByCondition,
            ScoreBasis.NotCombined => EvidenceState.NotCombined,
            _ when leftReason is EmptyReason.BlankInSource && rightReason is EmptyReason.BlankInSource => EvidenceState.BlankOnBoth,
            _ => EvidenceState.UnknownOnBoth,
        };
        return new FieldEvidence(new FieldId(step.Field.Name), state, leftReason, rightReason);
    }

    // Every score is measured before any attribution is finished, so the field declaration order never lets a root be
    // read unmeasured (NotCompared). A Finished attribution is finished last, from its roots' finished outcomes: an
    // attributed root counts with the outcome its own attribution gives it (spec v3 §6, §7.4, §10.1; #218).
    private static Examination Materialize(RowContext left, RowContext right, DiffPlan plan, bool collectEvidence)
    {
        var scores = new FieldScore[plan.Steps.Length];
        var measured = new FieldOutcome[plan.Steps.Length];
        for (var index = 0; index < plan.Steps.Length; index++)
        {
            scores[index] = plan.Evidenced ? MeasureEvidence(plan.Steps[index], left, right, plan) : Measure(plan.Steps[index], left, right, plan.Midpoint);
            measured[index] = scores[index].Outcome;
        }

        var outcomes = new FieldOutcome[plan.Steps.Length];
        for (var index = 0; index < plan.Steps.Length; index++)
        {
            outcomes[index] = plan.Steps[index].Formula is { Stage: AttributionStage.Finished }
                ? measured[index]
                : Finish(plan.Steps[index], scores[index], new RootOutcomes(plan.Steps, measured), plan, left, right);
        }

        for (var index = 0; index < plan.Steps.Length; index++)
        {
            if (plan.Steps[index].Formula is { Stage: AttributionStage.Finished })
                outcomes[index] = Finish(plan.Steps[index], scores[index], new RootOutcomes(plan.Steps, outcomes), plan, left, right);
        }

        var diffs = new List<FieldDiff>();
        List<FieldEvidence>? evidence = null;
        var measuredCount = 0;
        var substantive = 0;
        for (var index = 0; index < plan.Steps.Length; index++)
        {
            var step = plan.Steps[index];
            var score = scores[index];
            measuredCount += score.Basis is ScoreBasis.Skipped or ScoreBasis.NotCombined ? 0 : 1;
            substantive += score.Basis is ScoreBasis.Skipped or ScoreBasis.NotCombined || step.ByConstruction ? 0 : 1;
            if (outcomes[index] is FieldOutcome.Exact or FieldOutcome.NotCompared)
            {
                if (collectEvidence && Unremarked(step, score, outcomes[index], new RootOutcomes(plan.Steps, outcomes), plan, left, right) is { } remark)
                    (evidence ??= []).Add(remark);
                continue;
            }

            diffs.Add(new FieldDiff(
                new FieldId(step.Field.Name),
                outcomes[index],
                Value(left, step.Field.Name),
                Value(right, step.Field.Name),
                CauseOf(score.Basis) is UnresolvedCause.EmptyValue ? new Delta(DeltaKind.None, 0m, 0) : new Delta(DeltaOf(step, left, right), score.Number, score.Days),
                new ToleranceId(step.ConserveTolerance ? "ConserveAbsolute" : step.Tolerance?.Kind ?? "Exact"),
                new AttributionId(step.Attribution ?? ""),
                Roots(step, score, new RootOutcomes(plan.Steps, outcomes), plan, left, right))
            {
                Cause = CauseOf(score, outcomes[index]),
            });
        }

        return new Examination([.. diffs], evidence is null ? [] : [.. evidence], measuredCount) { Substantive = substantive };
    }

    // A field that is not among the differences and is not a plain agreement: skipped, empty on both sides, or explained away.
    private static FieldEvidence? Unremarked(DiffStep step, FieldScore score, FieldOutcome outcome, RootOutcomes roots, DiffPlan plan, RowContext left, RowContext right) =>
        score.Basis is ScoreBasis.Skipped or ScoreBasis.NotCombined or ScoreBasis.BothEmpty
            ? Evidence(step, score, left, right)
            : score.Outcome is not FieldOutcome.Exact and not FieldOutcome.NotCompared
                ? Evidence(step, score, left, right) with
                {
                    State = EvidenceState.Explained,
                    Attribution = new AttributionId(step.Attribution ?? ""),
                    AttributedTo = Roots(step, score, roots, plan, left, right),
                }
                : null;

    // A value on one side only has no difference to measure, so its delta has no kind.
    private static DeltaKind DeltaOf(DiffStep step, RowContext left, RowContext right) =>
        left.IsNull(step.Field.Name) != right.IsNull(step.Field.Name)
            ? DeltaKind.None
            : step.Field.Type switch { FieldType.Date => DeltaKind.Days, FieldType.Decimal => DeltaKind.Number, _ => DeltaKind.None };

    // roots holds the outcome each root field counts with.
    private static FieldOutcome Finish(DiffStep step, FieldScore score, RootOutcomes roots, DiffPlan plan, RowContext left, RowContext right) =>
        score.Outcome is FieldOutcome.Exact or FieldOutcome.NotCompared or FieldOutcome.Unresolved
            ? score.Outcome
            : step.Formula switch
            {
                { } attribution when plan.Evidenced is false => FormatOne(step, attribution, score, roots, plan, left, right).Outcome,
                { } attribution => AttributionGate.Of(step, roots, left, right, score.Number, plan.Midpoint, plan.Evidenced) switch
                {
                    AttributionVerdict.Explained => attribution.Outcome(roots),
                    AttributionVerdict.Unresolved when score.Outcome is FieldOutcome.Break => FieldOutcome.Unresolved,
                    _ => score.Outcome,
                },
                _ => score.Outcome,
            };

    private static ImmutableArray<string> Roots(DiffStep step, FieldScore score, RootOutcomes outcomes, DiffPlan plan, RowContext left, RowContext right) => step.Formula switch
    {
        { } attribution when plan.Evidenced is false => FormatOne(step, attribution, score, outcomes, plan, left, right).AttributedTo,
        { } attribution when AttributionGate.Of(step, outcomes, left, right, score.Number, plan.Midpoint, plan.Evidenced) is AttributionVerdict.Explained => attribution.AttributedTo(outcomes),
        _ => [],
    };

    // Both null cells are Exact, and one null cell is a Break.
    // When applicableWhen is set, the field is skipped only if both sides miss it.
    private static FieldScore Measure(DiffStep step, RowContext left, RowContext right, MidpointMode midpoint)
    {
        if (step.ApplicableWhen is not null && WhenMatcher.Holds(step.ApplicableWhen, left) is false && WhenMatcher.Holds(step.ApplicableWhen, right) is false)
            return new FieldScore(FieldOutcome.NotCompared, 0m, 0, ScoreBasis.Skipped);
        var missingLeft = left.IsNull(step.Field.Name);
        var missingRight = right.IsNull(step.Field.Name);
        if (missingLeft && missingRight)
            return new FieldScore(FieldOutcome.Exact, 0m, 0, ScoreBasis.BothEmpty);
        if (missingLeft || missingRight)
            return new FieldScore(FieldOutcome.Break, 0m, 0);
        if (left.Values[step.Field.Name].Type != step.Field.Type || right.Values[step.Field.Name].Type != step.Field.Type)
            return new FieldScore(FieldOutcome.Break, 0m, 0);
        return step.Field.Type switch
        {
            FieldType.Decimal => Decimal(step, left, right, midpoint),
            FieldType.Date => Date(step, left, right),
            FieldType.Symbol => Text(left.Pool.Symbol(left.Values[step.Field.Name].Interned), right.Pool.Symbol(right.Values[step.Field.Name].Interned)),
            FieldType.Identifier => Text(left.Pool.Identifier(left.Values[step.Field.Name].Interned).Value, right.Pool.Identifier(right.Values[step.Field.Name].Interned).Value),
            FieldType.Text => Text(left.Values[step.Field.Name].Text, right.Values[step.Field.Name].Text),
            _ => new FieldScore(FieldOutcome.Break, 0m, 0),
        };
    }

    private static FieldScore Decimal(DiffStep step, RowContext left, RowContext right, MidpointMode midpoint)
    {
        var scaledLeft = Rounding.Round(left.Values[step.Field.Name].Number, step.Field.Scale, midpoint);
        var scaledRight = Rounding.Round(right.Values[step.Field.Name].Number, step.Field.Scale, midpoint);
        Numbers.Compare(in scaledLeft, in scaledRight, out var delta);
        if (delta.Number == 0m)
            return new FieldScore(FieldOutcome.Exact, 0m, 0);
        return new FieldScore(Within(step, left, right, scaledLeft, scaledRight, delta.Number) ? FieldOutcome.WithinTolerance : FieldOutcome.Break, delta.Number, 0);
    }

    // Only a Days tolerance allows a gap. Any other kind, including a missing tolerance, allows zero days.
    private static FieldScore Date(DiffStep step, RowContext left, RowContext right)
    {
        var scaledLeft = left.Values[step.Field.Name].Date;
        var scaledRight = right.Values[step.Field.Name].Date;
        Dates.Compare(in scaledLeft, in scaledRight, out var delta);
        if (delta.Days == 0)
            return new FieldScore(FieldOutcome.Exact, 0m, 0);
        var allowed = step.Tolerance is { Kind: "Days", Days: { } days } && Holds(step.Tolerance.When, left, right) ? days : 0;
        return new FieldScore(Math.Abs(delta.Days) <= allowed ? FieldOutcome.WithinTolerance : FieldOutcome.Break, 0m, delta.Days);
    }

    private static FieldScore Text(string? left, string? right) =>
        string.Equals(left, right, StringComparison.Ordinal) ? new FieldScore(FieldOutcome.Exact, 0m, 0) : new FieldScore(FieldOutcome.Break, 0m, 0);

    // The tolerance when must hold on both sides. One side failing it leaves a Break.
    private static bool Within(DiffStep step, RowContext left, RowContext right, decimal scaledLeft, decimal scaledRight, decimal delta)
    {
        if (step.Tolerance is not { } tolerance || tolerance.Kind is "Exact" or "Attributed" || Holds(tolerance.When, left, right) is false)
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

    // A tolerance excluded by notEquals needs a subject that holds something: a blank one does not grant it.
    private static bool Holds(WhenClause? when, RowContext left, RowContext right) =>
        when is null || (WhenMatcher.Holds(when, left) && WhenMatcher.Holds(when, right) && Subject(when, left) && Subject(when, right));

    private static bool Subject(WhenClause when, RowContext row) =>
        when is not { EqualsValue: null, NotEquals: not null } || string.IsNullOrWhiteSpace(WhenMatcher.Text(row, when.Field)) is false;

    // An allowance past the decimal range cannot be computed, so the delta is not within it (#224).
    private static bool Relative(decimal abs, decimal left, decimal right, decimal ratio)
    {
        var scale = Abs(left) > Abs(right) ? Abs(left) : Abs(right);
        return scale is not 0m && CheckedDecimal.Multiply(ratio, scale) is { } allowed && abs <= allowed;
    }

    // A null cell is reported as text, whatever type the field has.
    private static CanonicalValue Value(RowContext row, string field) => row.Values.TryGetValue(field, out var cell) && !cell.IsNull
        ? new CanonicalValue(cell.Type, false, cell.Number, cell.Date, cell.Interned, row.Display(field))
        : new CanonicalValue(FieldType.Text, true, 0m, default, 0) { Reason = row.EmptyReasonOf(field) };

    private static decimal Abs(decimal value) => value < 0m ? -value : value;

    private readonly record struct FieldScore(FieldOutcome Outcome, decimal Number, int Days, ScoreBasis Basis = ScoreBasis.Measured);

    private enum ScoreBasis
    {
        Measured,
        BothEmpty,
        Skipped,
        NotCombined,
        EmptyValue,
        ApplicabilityUnknown,
        ToleranceUnknown,
    }
}
