using System.Globalization;
using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace RecDiffy.IO.Tests;

internal sealed record Sheet(string Name, IReadOnlyList<object?[]> Rows, int FirstRow = 1, bool Hidden = false);
