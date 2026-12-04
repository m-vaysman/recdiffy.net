using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace RecDiffy.Excel.Model;

internal sealed record Workbook(IReadOnlyList<Sheet> Sheets, IReadOnlyList<DefinedName> Names);
