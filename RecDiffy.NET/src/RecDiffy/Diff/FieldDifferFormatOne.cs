using System.Collections.Immutable;
using RecDiffy.Results;
using RecDiffy.Rules;

namespace RecDiffy;

// Profile format version 1 reads an attributed field as it did before the read contract, and may only become less favourable.
internal static partial class FieldDiffer
{
    // The attribution as the release before the read contract ran it: its own explanation, its own outcome, its own roots. The
    // read contract's explanation can only take that away, so a term the profile did not accept still leaves the outcome a
    // Break, and a Break that stays a Break still names the roots that moved.
    private static (FieldOutcome Outcome, ImmutableArray<string> AttributedTo) FormatOne(DiffStep step, IAttribution attribution, FieldScore score, RootOutcomes roots, DiffPlan plan, RowContext left, RowContext right)
    {
        var released = step.FormatOne ?? attribution;
        return roots.AllCompared(released.Roots) && released.Explains(left, right, step.Field, score.Number, plan.Midpoint)
            ? Released(released, step, score, roots, plan, left, right)
            : (score.Outcome, []);
    }

    private static (FieldOutcome Outcome, ImmutableArray<string> AttributedTo) Released(IAttribution released, DiffStep step, FieldScore score, RootOutcomes roots, DiffPlan plan, RowContext left, RowContext right)
    {
        var accepted = AttributionGate.Of(step, roots, left, right, score.Number, plan.Midpoint, plan.Evidenced) is AttributionVerdict.Explained;
        var outcome = released.Outcome(roots);
        var kept = accepted is false && score.Outcome is FieldOutcome.Break ? FieldOutcome.Break : outcome;
        return (kept, kept == outcome ? released.AttributedTo(roots) : []);
    }
}
