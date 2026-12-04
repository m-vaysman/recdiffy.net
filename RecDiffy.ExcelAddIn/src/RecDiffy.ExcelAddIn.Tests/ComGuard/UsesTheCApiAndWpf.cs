using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using ExcelDna.Integration;
using ExcelDna.Integration.CustomUI;

namespace RecDiffy.ExcelAddIn.Tests.ComGuard;

internal static class UsesTheCApiAndWpf
{
    public static object Values(ExcelReference range) => range.GetValue();

    public static object Handle() => XlCall.Excel(XlCall.xlGetHwnd);

    public static void Later(ExcelAction action) => ExcelAsyncUtil.QueueAsMacro(action);

    public static string? Choose() =>
        new Microsoft.Win32.OpenFileDialog { Title = "Choose a workbook" }.ShowDialog() is true ? "chosen" : null;

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static extern uint GetDpiForSystem();
}
