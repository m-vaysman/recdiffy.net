using System.Text.Json.Serialization;

namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record WorkbookSource(string Workbook, string? Path, string Sheet, string Address) : SourceSetup;
