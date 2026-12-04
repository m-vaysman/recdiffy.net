using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace RecDiffy.Excel.Model;

[StructLayout(LayoutKind.Sequential)]
internal readonly record struct CellAddress(int Row, int Column);
