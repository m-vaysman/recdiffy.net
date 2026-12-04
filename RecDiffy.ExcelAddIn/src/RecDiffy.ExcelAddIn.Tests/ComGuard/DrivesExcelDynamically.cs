using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using ExcelDna.Integration;
using ExcelDna.Integration.CustomUI;

namespace RecDiffy.ExcelAddIn.Tests.ComGuard;

internal static class DrivesExcelDynamically
{
    public static object? Workbook(dynamic excel) => excel.ActiveWorkbook;
}
