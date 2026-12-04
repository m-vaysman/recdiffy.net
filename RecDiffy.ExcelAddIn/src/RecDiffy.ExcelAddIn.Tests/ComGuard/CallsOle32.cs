using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using ExcelDna.Integration;
using ExcelDna.Integration.CustomUI;

namespace RecDiffy.ExcelAddIn.Tests.ComGuard;

internal static class CallsOle32
{
    [DllImport("ole32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    public static extern int CoInitialize(nint reserved);
}
