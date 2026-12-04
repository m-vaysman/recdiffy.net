using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using ExcelDna.Integration;
using ExcelDna.Integration.CustomUI;

namespace RecDiffy.ExcelAddIn.Tests.ComGuard;

internal static class TakesExcelInterop
{
    public static object Keep(Microsoft.Office.Interop.Excel.Workbook workbook) => workbook;
}
