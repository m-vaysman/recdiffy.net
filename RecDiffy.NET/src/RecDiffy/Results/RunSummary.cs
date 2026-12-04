using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy.Results;

/// <summary>The counts of one run. Eight of them count entries and two count input rows.</summary>
/// <remarks>
/// An entry can hold several input rows, and a row is one <see cref="RowResult"/>. So do not add an entry count to a
/// row count: <c>LeftOnly + Quarantined</c> is not a number of rows. To count rows, group
/// <see cref="IReconciliationResult.Rows"/> by <see cref="RowResult.Disposition"/>.
/// </remarks>
/// <param name="Matched">Counts entries: those whose alignment is <see cref="Alignment.Matched"/>.</param>
/// <param name="Exact">Counts entries: the matched entries whose outcome is <see cref="FieldOutcome.Exact"/>. Under format version 1, <c>Exact</c>, <c>WithinTolerance</c> and <c>Break</c> add up to <c>Matched</c>; under version 2, <see cref="Unresolved"/> and <see cref="NothingCompared"/> make up the rest.</param>
/// <param name="WithinTolerance">Counts entries: the matched entries whose outcome is <see cref="FieldOutcome.WithinTolerance"/>.</param>
/// <param name="Break">Counts entries: the matched entries whose outcome is <see cref="FieldOutcome.Break"/>.</param>
/// <param name="LeftOnly">Counts entries: those whose alignment is <see cref="Alignment.LeftOnly"/>. One entry can hold several input rows, such as the legs of a package.</param>
/// <param name="RightOnly">Counts entries: those whose alignment is <see cref="Alignment.RightOnly"/>. One entry can hold several input rows, such as the legs of a package.</param>
/// <param name="Ambiguous">Counts entries: those whose alignment is <see cref="Alignment.Ambiguous"/>. Each is a cluster that can hold many rows.</param>
/// <param name="SearchIncomplete">Counts entries: those whose alignment is <see cref="Alignment.SearchIncomplete"/>. Each is a cluster that can hold many rows.</param>
/// <param name="Quarantined">Counts input rows: those whose disposition is <see cref="Disposition.Quarantined"/>.</param>
/// <param name="Suppressed">Counts input rows: those whose disposition is <see cref="Disposition.Suppressed"/>.</param>
public sealed record RunSummary(
    int Matched,
    int Exact,
    int WithinTolerance,
    int Break,
    int LeftOnly,
    int RightOnly,
    int Ambiguous,
    int SearchIncomplete,
    int Quarantined,
    int Suppressed)
{
    /// <summary>Per path, in the profile's order, and per compared field, in the path's declared order: how the field fared over the path's matched entries. A path with no matched entry has rows of zeros.</summary>
    public ImmutableArray<FieldCoverage> Coverage() => Rows;

    /// <summary>Counts entries: the matched entries whose outcome is <see cref="FieldOutcome.Unresolved"/>. Only a profile of format version 2 produces them. With <see cref="NothingCompared"/>, <c>Exact</c>, <c>WithinTolerance</c> and <c>Break</c> they add up to <c>Matched</c>. <c>Exact</c>, <c>WithinTolerance</c> and <c>Break</c> alone add up to <c>Matched</c> only under format version 1.</summary>
    public int Unresolved() => UnresolvedEntries;

    /// <summary>Counts entries: the matched entries whose outcome is <see cref="FieldOutcome.NothingCompared"/>. Only a profile of format version 2 produces them.</summary>
    public int NothingCompared() => NothingComparedEntries;

    // Not public properties, so the summary's text stays the ten counts it has always printed.
    internal int UnresolvedEntries { get; init; }

    internal int NothingComparedEntries { get; init; }

    // Not a public property, so the summary's text stays the ten counts it has always printed.
    internal ImmutableArray<FieldCoverage> Rows { get; init; } = [];

    // An immutable array compares by reference, so two runs that counted the same would otherwise differ.
    public bool Equals(RunSummary? other) =>
        other is not null
        && (Matched, Exact, WithinTolerance, Break, LeftOnly, RightOnly, Ambiguous, SearchIncomplete, Quarantined, Suppressed)
            == (other.Matched, other.Exact, other.WithinTolerance, other.Break, other.LeftOnly, other.RightOnly, other.Ambiguous, other.SearchIncomplete, other.Quarantined, other.Suppressed)
        && (UnresolvedEntries, NothingComparedEntries) == (other.UnresolvedEntries, other.NothingComparedEntries)
        && Rows.AsSpan().SequenceEqual(other.Rows.AsSpan());

    public override int GetHashCode() => HashCode.Combine(Matched, Exact, WithinTolerance, Break, LeftOnly, RightOnly, Ambiguous, HashCode.Combine(SearchIncomplete, Quarantined, Suppressed, Rows.Length));
}
