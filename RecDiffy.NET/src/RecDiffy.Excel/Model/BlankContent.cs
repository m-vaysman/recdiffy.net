using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace RecDiffy.Excel.Model;

internal sealed record BlankContent : CellContent
{
    public static BlankContent Instance { get; } = new();
}
