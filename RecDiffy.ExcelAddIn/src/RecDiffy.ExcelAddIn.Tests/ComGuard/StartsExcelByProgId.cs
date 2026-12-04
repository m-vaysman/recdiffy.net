using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using ExcelDna.Integration;
using ExcelDna.Integration.CustomUI;

namespace RecDiffy.ExcelAddIn.Tests.ComGuard;

internal static class StartsExcelByProgId
{
    public static object? Start() =>
        Type.GetTypeFromProgID("Excel.Application") is { } excel ? Activator.CreateInstance(excel) : null;
}
