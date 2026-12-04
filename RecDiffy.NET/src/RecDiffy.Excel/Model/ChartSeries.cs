using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace RecDiffy.Excel.Model;

internal sealed record ChartSeries(string NameReference, string ValuesReference, string Color);
