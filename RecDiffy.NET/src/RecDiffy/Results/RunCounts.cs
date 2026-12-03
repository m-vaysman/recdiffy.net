namespace RecDiffy.Results;

/// <summary>
/// What one side's input rows became. Every row read lands in exactly one category, so
/// <c>Read = Matched + Ambiguous + SearchIncomplete + Unmatched + Quarantined + Suppressed</c>.
/// </summary>
/// <param name="Read">The input rows of the side, one <see cref="RowResult"/> each. Identical copies of a row count each.</param>
/// <param name="Matched">Rows whose disposition is <see cref="Disposition.Matched"/>.</param>
/// <param name="Ambiguous">Rows whose disposition is <see cref="Disposition.Ambiguous"/>.</param>
/// <param name="SearchIncomplete">Rows whose disposition is <see cref="Disposition.SearchIncomplete"/>.</param>
/// <param name="Unmatched">Rows whose disposition is <see cref="Disposition.LeftOnly"/> or <see cref="Disposition.RightOnly"/>, whether or not a route accepted them.</param>
/// <param name="Unrouted">Of the unmatched rows, those no path's route accepted. Not a category of its own: it is already in <paramref name="Unmatched"/>.</param>
/// <param name="Quarantined">Rows whose disposition is <see cref="Disposition.Quarantined"/>.</param>
/// <param name="Suppressed">Rows whose disposition is <see cref="Disposition.Suppressed"/>.</param>
public sealed record SideCounts(int Read, int Matched, int Ambiguous, int SearchIncomplete, int Unmatched, int Unrouted, int Quarantined, int Suppressed);

/// <summary>The counts a reader can check against what it received: the entries, and each side's rows by what became of them.</summary>
/// <param name="Entries">The number of <see cref="IReconciliationResult.Entries"/>.</param>
/// <param name="Left">The left side's rows.</param>
/// <param name="Right">The right side's rows.</param>
public sealed record RunCounts(int Entries, SideCounts Left, SideCounts Right);
