using RecDiffy.ExcelAddIn.ViewModels;

namespace RecDiffy.ExcelAddIn;

public sealed record DateRun(int Column, int FirstRow, int LastRow, bool HasTime);
