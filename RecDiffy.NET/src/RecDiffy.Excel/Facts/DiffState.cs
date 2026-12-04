using System.Collections.Immutable;
using RecDiffy.Results;

namespace RecDiffy.Excel.Facts;

internal enum DiffState
{
    Break,
    Tolerance,
    Attributed,
    Unresolved,
}
