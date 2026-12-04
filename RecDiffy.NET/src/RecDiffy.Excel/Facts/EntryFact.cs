using System.Collections.Immutable;
using RecDiffy.Results;

namespace RecDiffy.Excel.Facts;

internal sealed record EntryFact(
    int Index,
    ResultEntry Entry,
    RoleValues Ours,
    RoleValues Theirs,
    ImmutableArray<string> OursCurrencies,
    ImmutableArray<string> TheirsCurrencies,
    int SuppressedRows,
    ImmutableArray<string> RootFields,
    ImmutableArray<string> Diagnostics)
{
    public string Id => Entry.Id.Value;

    public string Short => Id.Length > 12 ? Id[..12] : Id;

    public bool IsMatched => Entry.Alignment is Alignment.Matched;

    public bool CurrencySplit => IsMatched && OursCurrencies.Length > 0 && TheirsCurrencies.Length > 0 && OursCurrencies.SequenceEqual(TheirsCurrencies) is false;

    public FieldValue Value(ReportRole role) => Ours[role].IsNull ? Theirs[role] : Ours[role];

    public string Text(ReportRole role) => Value(role).Text;

    public string Keys(Side side) => string.Join("; ", (side is Side.Left ? Entry.Left : Entry.Right).Select(member => member.RowKey));
}
