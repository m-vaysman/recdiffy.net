namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record ExcelRangePick(string Workbook, string Sheet, string Address, int FirstRow, int FirstColumn, int Rows, int Columns, string? Path = null);
