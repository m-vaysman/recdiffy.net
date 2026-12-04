using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace RecDiffy.Excel.Model;

internal sealed record DefinedName(string Name, string Reference);
