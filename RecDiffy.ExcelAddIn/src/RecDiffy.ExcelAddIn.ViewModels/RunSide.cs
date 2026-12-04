using System.Globalization;
using RecDiffy.Results;

namespace RecDiffy.ExcelAddIn.ViewModels;

public abstract record RunSide
{
    private RunSide()
    {
    }

    public sealed record Workbook(ExcelRangePick Range) : RunSide;

    public sealed record Csv(CsvSource Source) : RunSide;
}
