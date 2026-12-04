using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace RecDiffy.Excel.Model;

[StructLayout(LayoutKind.Sequential)]
internal readonly record struct CellRange(int FirstRow, int FirstColumn, int LastRow, int LastColumn)
{
    public string A1 => $"{Address.Column(FirstColumn)}{FirstRow.ToInvariant()}:{Address.Column(LastColumn)}{LastRow.ToInvariant()}";
}
