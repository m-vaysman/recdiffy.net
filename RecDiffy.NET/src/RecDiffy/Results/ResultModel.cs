using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy.Results;

public enum Disposition
{
    Matched,
    Ambiguous,
    SearchIncomplete,
    LeftOnly,
    RightOnly,
    Quarantined,
    Suppressed,
}

public enum InputValidity
{
    Valid,
    ValidWithWarnings,
    Invalid,
}

public enum FieldOutcome
{
    NotCompared,
    Exact,
    WithinTolerance,
    Break,

    /// <summary>Profile format version 2 only. The engine could not establish whether the field agrees: a value is unknown, or whether the field applies or may be given a tolerance is unknown. An unknown is never an agreement.</summary>
    Unresolved,

    /// <summary>Profile format version 2 only, for a matched entry. Identity is established and nothing more is claimed: no field the entry compares was measured except those the committing pass matched on, because the profile owed no comparison or left each one out.</summary>
    NothingCompared,
}

public enum PassVerdict
{
    Committed,
    NoKey,
    NoCandidate,
    Vetoed,
    Contest,
    SearchIncomplete,
}

[Flags]
public enum Composition
{
    None = 0,
    OneToOne = 1,
    ManyToOne = 2,
    OneToMany = 4,
    Package = 8,
    LifecycleCollapsed = 16,
}

public enum DeltaKind
{
    None,
    Number,
    Days,
}

public readonly record struct ToleranceId(string Value);

public readonly record struct AttributionId(string Value);

public readonly record struct Delta(DeltaKind Kind, decimal Number, int Days);

public readonly record struct CanonicalValue(FieldType Type, bool IsNull, decimal Number, DateOnly Date, int Interned, string? Text = null)
{
    /// <summary>Why the value is empty. <see cref="EmptyReason.NotEmpty"/> when it holds a value. It is not part of equality: two empty values are equal whatever emptied them.</summary>
    public EmptyReason Reason { get; init; }

    public bool Equals(CanonicalValue other) =>
        Type == other.Type && IsNull == other.IsNull && Number == other.Number && Date == other.Date && Interned == other.Interned && string.Equals(Text, other.Text, StringComparison.Ordinal);

    public override int GetHashCode() => HashCode.Combine(Type, IsNull, Number, Date, Interned, Text);
}

public readonly record struct FieldDiff(
    FieldId Field,
    FieldOutcome Outcome,
    CanonicalValue Left,
    CanonicalValue Right,
    Delta Delta,
    ToleranceId Tolerance,
    AttributionId Attribution,
    ImmutableArray<string> AttributedTo)
{
    /// <summary>Why the field is <see cref="FieldOutcome.Unresolved"/>. <see cref="UnresolvedCause.None"/> for any other outcome.</summary>
    public UnresolvedCause Cause { get; init; }
}

public readonly record struct GroupId(string Value)
{
    public override string ToString() => Value;
}

public readonly struct CanonicalRow
{
    private readonly RowContext _row;

    internal CanonicalRow(RowContext row) => _row = row;

    public bool IsNull(string field) => _row.IsNull(field);

    // A null cell is reported as text. The field type is kept only when the cell has a value.
    public CanonicalValue this[string field] => _row.Values.TryGetValue(field, out var cell) && !cell.IsNull
        ? new CanonicalValue(cell.Type, false, cell.Number, cell.Date, cell.Interned, _row.Display(field))
        : new CanonicalValue(FieldType.Text, true, 0m, default, 0) { Reason = _row.EmptyReasonOf(field) };

    public string Text(string field) => _row.Display(field) ?? "";
}

public sealed record Explanation(string? CommittedBy, IReadOnlyList<PassAttempt> Trail, IReadOnlyList<Hint> Hints);

public sealed record PassAttempt(string PassId, PassVerdict Verdict, string? Key, ImmutableArray<SourceRef> Candidates, string? Detail);

public sealed record Hint(string Code, string Detail);

public sealed record ResultEntry(
    GroupId Id,
    string PathId,
    Alignment Alignment,
    Composition Composition,
    FieldOutcome Outcome,
    ImmutableArray<SourceRef> Left,
    ImmutableArray<SourceRef> Right,
    ImmutableArray<FieldDiff> Diffs,
    Explanation Explanation)
{
    /// <summary>How many fields the entry's path compares. Zero for an entry that is not matched.</summary>
    public int FieldsCompared { get; init; }

    /// <summary>How many of those fields were measured: the compared fields less those skipped by an <c>applicableWhen</c> condition.</summary>
    public int FieldsMeasured { get; init; }

    /// <summary>The compared fields that are not a plain agreement of two established values and are not in <see cref="Diffs"/>. Empty when every field plainly agrees.</summary>
    public ImmutableArray<FieldEvidence> Evidence { get; init; } = [];
}

public sealed record RowResult(
    SourceRef Row,
    Disposition Disposition,
    SuppressionReason? Suppression,
    InputValidity Validity,
    IReadOnlyList<Diagnostic> Diagnostics,
    GroupId? EntryId);

public sealed record RunInfo(string ProfileHash, string ReferenceId, string ReferenceHash, string EngineVersion)
{
    /// <summary>How each side's text was read, keyed by side name (<c>left</c>, <c>right</c>).</summary>
    public IReadOnlyDictionary<string, SideReading> Reading { get; init; } = ImmutableDictionary<string, SideReading>.Empty;
}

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

internal interface IFieldComparer<T>
    where T : unmanaged
{
    FieldOutcome Compare(in T left, in T right, out Delta delta);
}

internal readonly struct DecimalComparer : IFieldComparer<decimal>
{
    public FieldOutcome Compare(in decimal left, in decimal right, out Delta delta)
    {
        var number = Difference(right, left);
        delta = new Delta(number == 0m ? DeltaKind.None : DeltaKind.Number, number, 0);
        return number == 0m ? FieldOutcome.Exact : FieldOutcome.Break;
    }

    // right - left overflows when the operands have opposite signs and the magnitude exceeds decimal.MaxValue.
    // The stand-in is one away from MinValue so a later absolute value does not overflow on negation.
    private static decimal Difference(decimal right, decimal left) =>
        left == right ? 0m
        : left >= 0m
            ? right < decimal.MinValue + left ? decimal.MinValue + 1m : right - left
            : right > decimal.MaxValue + left ? decimal.MaxValue : right - left;
}

internal readonly struct DateComparer : IFieldComparer<DateOnly>
{
    public FieldOutcome Compare(in DateOnly left, in DateOnly right, out Delta delta)
    {
        var days = right.DayNumber - left.DayNumber;
        delta = new Delta(days == 0 ? DeltaKind.None : DeltaKind.Days, 0m, days);
        return days == 0 ? FieldOutcome.Exact : FieldOutcome.Break;
    }
}
