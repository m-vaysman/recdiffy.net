using System.Text;

namespace RecDiffy.IO;

/// <summary>The workbook format of an Excel stream. A file path's extension gives its format.</summary>
public enum ExcelFormat
{
    Xlsx,
    Xlsb,
    Xls,
}
