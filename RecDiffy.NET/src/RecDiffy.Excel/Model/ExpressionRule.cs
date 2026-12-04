using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace RecDiffy.Excel.Model;

internal sealed record ExpressionRule(CellRange Range, string Formula, DiffStyle Style) : ConditionalRule(Range);
