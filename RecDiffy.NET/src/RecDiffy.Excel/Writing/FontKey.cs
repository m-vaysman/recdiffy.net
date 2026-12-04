using System.Collections.Immutable;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Spreadsheet;
using RecDiffy.Excel.Model;
using CellStyle = RecDiffy.Excel.Model.CellStyle;

namespace RecDiffy.Excel.Writing;

internal sealed record FontKey(bool Bold, bool Italic, bool Strike, bool Underline, string Color, double Size);
