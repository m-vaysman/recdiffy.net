using RecDiffy.Results;
using RecDiffy.Rules;

namespace RecDiffy;

/// <summary>What an attribution may say about one field's difference.</summary>
internal enum AttributionVerdict
{
    /// <summary>Every input was accepted, or an input is a Break, and the attribution's arithmetic closes: the attribution gives the outcome.</summary>
    Explained,

    /// <summary>The attribution does not explain the difference: an input differs and the profile did not accept the difference, an input is unknown in format version 1, or the arithmetic does not close. The field keeps its measured outcome.</summary>
    Unavailable,

    /// <summary>Format version 2: an input is unknown, so the explanation can be neither accepted nor refused.</summary>
    Unresolved,
}

/// <summary>
/// Whether an attribution explains a difference. The attribution answers "does the arithmetic close?"; this answers "was every
/// term of that arithmetic accepted by the profile?", and asks the first question only when the answer is yes. The engine
/// decides it once, here, from the inputs the attribution declares, and no attribution repeats it.
/// </summary>
internal static class AttributionGate
{
    // What a row holds in a field: a value, a blank the source states, or nothing known.
    private enum Held
    {
        Value,
        Blank,
        Unknown,
    }

    private enum Judgement
    {
        Accepted,
        Break,
        Differs,
        Unknown,
    }

    private enum Gate
    {
        Open,
        Closed,
        Unknown,
    }

    // An input the profile does not declare is not part of the reconciliation, so both sides are read as a blank in it. An
    // attribution that declares no inputs is held to its roots, as it always was.
    public static AttributionVerdict Of(DiffStep step, RootOutcomes roots, RowContext left, RowContext right, decimal delta, MidpointMode midpoint, bool evidenced) =>
        step.Formula is not { } attribution
            ? AttributionVerdict.Unavailable
            : (Uncarried(step, left), Uncarried(step, right)) switch
            {
                var (carriedLeft, carriedRight) => Judge(step, roots, carriedLeft, carriedRight, evidenced) switch
                {
                    Gate.Open when attribution.Explains(carriedLeft, carriedRight, step.Field, delta, midpoint) => AttributionVerdict.Explained,
                    Gate.Unknown => AttributionVerdict.Unresolved,
                    _ => AttributionVerdict.Unavailable,
                },
            };

    private static RowContext Uncarried(DiffStep step, RowContext row) =>
        step.Undeclared.Aggregate(
            row,
            (current, input) => current.Write(input.Field, CanonicalCell.Null(input.Role is AttributionInputRole.Term ? FieldType.Decimal : FieldType.Text, EmptyReason.BlankInSource), "attribution", null, null));

    private static Gate Judge(DiffStep step, RootOutcomes roots, RowContext left, RowContext right, bool evidenced) =>
        step switch
        {
            { Inputs: null, Formula: { } formula } => roots.AllCompared(formula.Roots) ? Gate.Open : Gate.Closed,
            { Inputs: { } inputs } => Judge(inputs, roots, left, right, evidenced),
            _ => Gate.Open,
        };

    // A Break input keeps the Break. An input that differs without the profile having accepted it ends the explanation. An
    // unknown input leaves it open, which format version 1 cannot say and so reads as closed. Only an input the profile
    // accepted, or one that is the same on both sides, is harmless.
    private static Gate Judge(AttributionInputs inputs, RootOutcomes roots, RowContext left, RowContext right, bool evidenced)
    {
        var terms = inputs.Terms.Select(field => Term(field, roots, left, right)).ToArray();
        var judgements = terms.Concat(inputs.Selectors.Select(field => Selector(field, left, right))).ToArray();
        return judgements switch
        {
            _ when terms.Contains(Judgement.Break) => Gate.Open,
            _ when judgements.Contains(Judgement.Differs) => Gate.Closed,
            _ when judgements.Contains(Judgement.Unknown) => evidenced ? Gate.Unknown : Gate.Closed,
            _ => Gate.Open,
        };
    }

    // A numeric term. The step's own outcome decides when the profile compared it. A term it did not compare must be the same on both sides.
    private static Judgement Term(string field, RootOutcomes roots, RowContext left, RowContext right)
    {
        var outcome = roots.Of(field);
        var moved = roots.Moved(field);
        return (HeldIn(left, field), HeldIn(right, field)) switch
        {
            _ when moved && outcome is FieldOutcome.Break => Judgement.Break,
            (Held.Unknown, _) or (_, Held.Unknown) => Judgement.Unknown,
            _ when outcome is FieldOutcome.Unresolved => Judgement.Unknown,
            _ when outcome is FieldOutcome.WithinTolerance => Judgement.Accepted,
            _ when !moved && outcome is FieldOutcome.Exact => Judgement.Accepted,
            _ => SameAmount(field, left, right) ? Judgement.Accepted : Judgement.Differs,
        };
    }

    // A value that selects the formula must be established, and the same, on both sides.
    private static Judgement Selector(string field, RowContext left, RowContext right) =>
        (HeldIn(left, field), HeldIn(right, field)) switch
        {
            (Held.Unknown, _) or (_, Held.Unknown) => Judgement.Unknown,
            (Held.Value, Held.Value) when left.Display(field) is null || right.Display(field) is null => Judgement.Unknown,
            _ => SameText(field, left, right) ? Judgement.Accepted : Judgement.Differs,
        };

    private static Held HeldIn(RowContext row, string field) =>
        row.EmptyReasonOf(field) switch
        {
            EmptyReason.NotEmpty => Held.Value,
            EmptyReason.BlankInSource => Held.Blank,
            _ => Held.Unknown,
        };

    // Both blank, or both the same text.
    private static bool SameText(string field, RowContext left, RowContext right) =>
        (HeldIn(left, field), HeldIn(right, field)) switch
        {
            (Held.Blank, Held.Blank) => true,
            (Held.Value, Held.Value) => string.Equals(left.Display(field), right.Display(field), StringComparison.Ordinal),
            _ => false,
        };

    // A term the profile did not compare adds the same amount to both sides when its decimals are equal, whatever the spelling,
    // and a blank the source states adds nothing, as zero does. A blank is not an unknown, which never reaches here.
    private static bool SameAmount(string field, RowContext left, RowContext right) =>
        (AmountOf(left, field), AmountOf(right, field)) is ({ } leftAmount, { } rightAmount) && leftAmount == rightAmount;

    private static decimal? AmountOf(RowContext row, string field) =>
        (HeldIn(row, field), row.Values.GetValueOrDefault(field)) switch
        {
            (Held.Blank, _) => 0m,
            (Held.Value, { Type: FieldType.Decimal } cell) => cell.Number,
            _ => null,
        };
}
