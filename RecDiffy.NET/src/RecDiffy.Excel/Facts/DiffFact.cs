using System.Collections.Immutable;
using RecDiffy.Results;

namespace RecDiffy.Excel.Facts;

internal sealed record DiffFact(
    int Index,
    EntryFact Entry,
    FieldDiff Diff,
    ReportRole? Role,
    FieldValue Ours,
    FieldValue Theirs,
    decimal? ToleranceAmount)
{
    public string Field => Diff.Field.Name;

    public decimal? Delta => Diff.Delta.Kind switch
    {
        DeltaKind.Number => Diff.Delta.Number,
        DeltaKind.Days => Diff.Delta.Days,
        _ => null,
    };

    public DiffState State => (Diff.AttributedTo.IsDefaultOrEmpty, Diff.Outcome) switch
    {
        (false, _) => DiffState.Attributed,
        (true, FieldOutcome.WithinTolerance) => DiffState.Tolerance,
        (true, FieldOutcome.Unresolved) => DiffState.Unresolved,
        _ => DiffState.Break,
    };
}
