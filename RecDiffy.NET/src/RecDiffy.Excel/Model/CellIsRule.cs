using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace RecDiffy.Excel.Model;

internal sealed record CellIsRule(CellRange Range, CellOperator Operator, IReadOnlyList<string> Formulas, DiffStyle Style) : ConditionalRule(Range);
