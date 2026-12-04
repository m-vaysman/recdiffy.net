using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace RecDiffy.Excel.Model;

internal sealed record ColorScaleRule(CellRange Range, string MinColor, string MaxColor) : ConditionalRule(Range);
