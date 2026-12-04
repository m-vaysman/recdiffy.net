using System.Collections.Immutable;
using RecDiffy.Results;

namespace RecDiffy.Excel.Facts;

internal sealed record RowFact(int Index, RowResult Row, EntryFact? Entry, RoleValues Values, bool ItemLead)
{
    public string Source => Row.Row.Source;

    public bool PairCurrencySplit => Entry is { CurrencySplit: true } && Row.Disposition is Disposition.Matched;
}
