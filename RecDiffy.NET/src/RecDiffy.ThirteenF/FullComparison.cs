using System.Collections.Immutable;
using RecDiffy.Results;

namespace RecDiffy.ThirteenF;

internal sealed record FullComparison(
    ManagerHit Manager,
    int Unchanged,
    int Changed,
    int New,
    int Exited,
    decimal PriorTotalUsd,
    decimal CurrentTotalUsd,
    ImmutableArray<HoldingRow> AllRows)
{
    public QuarterComparison Slice(FilingRef prior, FilingRef current, HoldingStatus? filter, int page, int pageSize)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(page, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);

        var filtered = filter is { } status
            ? [.. AllRows.Where(row => row.Status == status)]
            : AllRows;

        var skip = (long)(page - 1) * pageSize;
        IReadOnlyList<HoldingRow> pageRows = skip >= filtered.Length
            ? []
            : [.. filtered.Skip((int)skip).Take(pageSize)];

        return new QuarterComparison(
            Manager,
            prior,
            current,
            Unchanged,
            Changed,
            New,
            Exited,
            PriorTotalUsd,
            CurrentTotalUsd,
            pageRows,
            filtered.Length,
            page,
            pageSize);
    }
}
