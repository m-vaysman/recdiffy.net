using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace RecDiffy.Excel.Model;

internal sealed class AddressOrder : IComparer<CellAddress>
{
    public static AddressOrder Instance { get; } = new();

    public int Compare(CellAddress x, CellAddress y) =>
        x.Row != y.Row ? x.Row.CompareTo(y.Row) : x.Column.CompareTo(y.Column);
}
