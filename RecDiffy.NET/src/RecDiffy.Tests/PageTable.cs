using System.Globalization;
using System.Text.RegularExpressions;
using RecDiffy.Results;

namespace RecDiffy.Tests;

internal sealed record PageTable(IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<string>> Rows);
