using System.Globalization;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace RecDiffy.Excel.Tests.Support;

/// <summary>One cell as read back from a written or recalculated workbook.</summary>
internal sealed record BookCell(string Address, string? Formula, string? Value, bool IsError)
{
    public decimal? Number => decimal.TryParse(Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;
}
