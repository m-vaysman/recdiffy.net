using System.Collections.Immutable;
using System.Globalization;

namespace RecDiffy.Rules;

public enum RulePhase
{
    Identify = 1,
    Parse = 2,
    Derive = 3,
    Validate = 4,
}

public interface INormalizationRule
{
    string RuleId { get; }

    RulePhase Phase { get; }

    IReadOnlyList<FieldId> Reads { get; }

    IReadOnlyList<FieldId> Writes { get; }

    void Apply(ref RowContext row);
}

public sealed record RowContext
{
    // Every row starts from this one empty table: writes return a new table and leave the shared one empty.
    private static readonly ImmutableDictionary<string, CanonicalCell> EmptyValues =
        ImmutableDictionary.Create<string, CanonicalCell>(StringComparer.Ordinal);

    public required string RowKey { get; init; }

    public required Side Side { get; init; }

    public required IReadOnlyDictionary<string, object?> Raw { get; init; }

    internal InternPool Pool { get; init; } = InternPool.Empty;

    // Set only while a rule runs whose source column is in neither the raw cells nor the canonical values.
    internal bool ReadsAbsentColumn { get; init; }

    // Set by intake for a profile of format version 2: two empty writes to one field keep the less favourable reason. Otherwise the
    // first reason stays, as it always did.
    internal bool KeepsLessFavourableReason { get; init; }

    public ReferenceDataSet Reference { get; init; } = ReferenceDataSet.Empty;

    internal InstrumentMaster Instruments { get; init; } = InstrumentMaster.Empty;

    public required ImmutableDictionary<string, CanonicalCell> Values { get; init; }

    public required ImmutableList<Diagnostic> Diagnostics { get; init; }

    public required ImmutableList<TraceStep> Traces { get; init; }

    // The raw cells are copied under ordinal comparison. The caller's comparer does not survive.
    public static RowContext Create(string rowKey, Side side, IReadOnlyDictionary<string, object?> raw)
    {
        ArgumentNullException.ThrowIfNull(rowKey);
        ArgumentNullException.ThrowIfNull(raw);
        return new()
        {
            RowKey = rowKey,
            Side = side,
            Raw = raw.ToImmutableDictionary(StringComparer.Ordinal),
            Pool = InternPool.Empty,
            Reference = ReferenceDataSet.Empty,
            Instruments = InstrumentMaster.Empty,
            Values = EmptyValues,
            Diagnostics = [],
            Traces = [],
        };
    }

    // Intake's path (#395). The source built these cells for this one row and kept no reference to them, so they are
    // kept as they are, behind a read-only view, and not copied into a second dictionary as Create copies a caller's.
    internal static RowContext CreateOwned(string rowKey, Side side, IReadOnlyDictionary<string, object?> cells, ReferenceDataSet reference, bool keepsLessFavourableReason = false) =>
        new()
        {
            RowKey = rowKey,
            Side = side,
            KeepsLessFavourableReason = keepsLessFavourableReason,
            Raw = new OwnedCells(cells),
            Pool = InternPool.Empty,
            Reference = reference,
            Instruments = InstrumentMaster.Empty,
            Values = EmptyValues,
            Diagnostics = [],
            Traces = [],
        };

    public bool IsNull(string field) => !Values.TryGetValue(field, out var cell) || cell.IsNull;

    // Why a field holds no value: a field no rule wrote was never written, and an empty cell keeps the reason it was written with.
    internal EmptyReason EmptyReasonOf(string field) =>
        Values.TryGetValue(field, out var cell)
            ? cell switch
            {
                { IsNull: false } => EmptyReason.NotEmpty,
                { Reason: EmptyReason.NotEmpty } => EmptyReason.NeverWritten,
                _ => cell.Reason,
            }
            : EmptyReason.NeverWritten;

    public RowContext Write(string field, CanonicalCell cell, string ruleId, string? raw, string? canonical) =>
        this with
        {
            Values = KeepsLessFavourableReason
                ? EmptyReasonPrecedence.Place(Values, field, Classified(field, cell, raw))
                : Values.SetItem(field, Classified(field, cell, raw)),
            Traces = Traces.Add(new TraceStep(ruleId, field, raw, canonical)),
        };

    // A null written without a reason takes one from the text the rule says it read. No text, or blank text, is a blank
    // source cell. Text equal to one of this row's own source cells is a value the rule could not read. Any other text is
    // a value an earlier rule wrote and this rule dropped. A null written over a value the field already holds erases it,
    // whatever the text was: a blank cell that replaces a known value is not a blank field.
    private CanonicalCell Classified(string field, CanonicalCell cell, string? raw) =>
        cell is { IsNull: true, Reason: EmptyReason.NotEmpty }
            ? cell with
            {
                Reason = raw switch
                {
                    _ when Values.TryGetValue(field, out var held) && held.IsNull is false => EmptyReason.ErasedByRule,
                    null when ReadsAbsentColumn => EmptyReason.ColumnAbsent,
                    null => EmptyReason.BlankInSource,
                    _ when string.IsNullOrWhiteSpace(raw) => EmptyReason.BlankInSource,
                    _ when ReadsSourceCell(raw) => EmptyReason.Unreadable,
                    _ => EmptyReason.ErasedByRule,
                },
            }
            : cell;

    private bool ReadsSourceCell(string raw)
    {
        var text = raw.Trim();
        return Raw.Values.Any(value => string.Equals(InvariantText.Of(value)?.Trim(), text, StringComparison.Ordinal) || string.Equals(value?.ToString()?.Trim(), text, StringComparison.Ordinal));
    }

    // A column that is not there is not a blank cell. Only the rule's own "from" column is known here.
    internal bool LacksColumn(string column) => Raw.ContainsKey(column) is false && Values.ContainsKey(column) is false;

    internal RowContext WithPool(InternPool pool) => this with { Pool = pool };

    public RowContext Diagnose(string code, DiagnosticSeverity severity, string ruleId, string? field, string? raw) =>
        this with { Diagnostics = Diagnostics.Add(new Diagnostic(code, severity, ruleId, field, raw)) };

    // An unknown cell type displays as null even when the cell is present.
    public string? Display(string field) =>
        Values.TryGetValue(field, out var cell) && !cell.IsNull
            ? cell.Type switch
            {
                FieldType.Decimal => cell.Number.ToString(CultureInfo.InvariantCulture),
                FieldType.Date => cell.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                FieldType.Symbol => Pool.Symbol(cell.Interned),
                FieldType.Identifier => Pool.Identifier(cell.Interned).Value,
                FieldType.Text => cell.Text,
                _ => null,
            }
            : null;
}
