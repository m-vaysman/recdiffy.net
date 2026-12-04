using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using ExcelDna.Integration;
using ExcelDna.Integration.CustomUI;

namespace RecDiffy.ExcelAddIn.Tests.ComGuard;

internal static class DrivesExcelByInvokeMember
{
    public static object? Workbook(object excel) =>
        excel.GetType().InvokeMember("ActiveWorkbook", BindingFlags.GetProperty, binder: null, excel, args: null, CultureInfo.InvariantCulture);
}
