using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace RecDiffy.Excel.Model;

internal sealed record DataBarRule(CellRange Range, string Color, decimal Minimum, decimal Maximum) : ConditionalRule(Range);
