using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using RecDiffy.Results;
using RecDiffy.Rules;

namespace RecDiffy;

internal sealed class ReconciliationResult(
    RunInfo run,
    ImmutableArray<ResultEntry> entries,
    ImmutableArray<RowResult> rows,
    RunSummary summary,
    RunCounts counts,
    Dictionary<GroupId, (RowContext Left, RowContext Right)> projections,
    Dictionary<SourceRef, RowContext> contexts) : IReconciliationResult
{
    private readonly Dictionary<GroupId, (RowContext Left, RowContext Right)> _projections = projections ?? throw new ArgumentNullException(nameof(projections));
    private readonly Dictionary<SourceRef, RowContext> _rows = contexts ?? throw new ArgumentNullException(nameof(contexts));

    public RunInfo Run { get; } = run ?? throw new ArgumentNullException(nameof(run));

    public ImmutableArray<ResultEntry> Entries { get; } = entries;

    public ImmutableArray<RowResult> Rows { get; } = rows;

    public RunSummary Summary { get; } = summary ?? throw new ArgumentNullException(nameof(summary));

    public RunCounts Counts { get; } = counts ?? throw new ArgumentNullException(nameof(counts));

    public ISideBySideView BuildSideBySide(SideBySideSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        return SideBySideBuilder.Build(this, spec);
    }

    // Only a matched entry has a projection. A residue id throws.
    public CanonicalRow Projection(GroupId entry, Side side)
    {
        var pair = _projections[entry];
        return new CanonicalRow(side == Side.Left ? pair.Left : pair.Right);
    }

    public CanonicalRow Canonical(SourceRef row) => new(_rows[row]);

    internal RowContext ConsolidatedItem(SourceRef row) => _rows[row];

    public IReadOnlyList<TraceStep> Trace(SourceRef row) => _rows[row].Traces;

    public string? Raw(SourceRef row, string column)
    {
        ArgumentNullException.ThrowIfNull(column);
        return _rows[row].Raw.TryGetValue(column, out var value) ? InvariantText.Of(value) : null;
    }

    // Text values format as empty. Decimal, date, symbol and identifier are the types that produce text.
    public string Format(in CanonicalValue value) => value.Type switch
    {
        FieldType.Decimal when value.IsNull => "",
        FieldType.Decimal => value.Number.ToString(CultureInfo.InvariantCulture),
        FieldType.Date when value.IsNull => "",
        FieldType.Date => value.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        FieldType.Symbol or FieldType.Identifier => value.IsNull ? "" : value.Text ?? "",
        _ => "",
    };
}
