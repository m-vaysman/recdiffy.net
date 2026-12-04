namespace RecDiffy.ThirteenF;

public sealed record QuarterComparison(
    ManagerHit Manager,
    FilingRef Prior,
    FilingRef Current,
    int Unchanged,
    int Changed,
    int New,
    int Exited,
    decimal PriorTotalUsd,
    decimal CurrentTotalUsd,
    IReadOnlyList<HoldingRow> Rows,
    int TotalRows,
    int Page,
    int PageSize);
