using System.Collections.Immutable;
using RecDiffy.Results;

namespace RecDiffy.Excel.Facts;

internal sealed record ReportFacts(
    ImmutableArray<EntryFact> Entries,
    ImmutableArray<RowFact> Rows,
    ImmutableArray<DiffFact> Diffs,
    ImmutableArray<OpenItem> OpenItems,
    ImmutableArray<string> Passes)
{
    public ILookup<string, RowFact> RowsByEntry { get; } = Rows.Where(row => row.Entry is not null).ToLookup(row => row.Entry!.Id, StringComparer.Ordinal);

    public ILookup<string, DiffFact> DiffsByEntry { get; } = Diffs.ToLookup(diff => diff.Entry.Id, StringComparer.Ordinal);

    public ImmutableDictionary<SourceRef, RowFact> RowByRef { get; } = Rows.ToImmutableDictionary(row => row.Row.Row);
}
