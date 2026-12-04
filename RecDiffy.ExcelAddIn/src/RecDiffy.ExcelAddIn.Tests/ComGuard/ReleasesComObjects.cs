using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using ExcelDna.Integration;
using ExcelDna.Integration.CustomUI;

namespace RecDiffy.ExcelAddIn.Tests.ComGuard;

internal static class ReleasesComObjects
{
    public static int Release(object excel) => Marshal.ReleaseComObject(excel);
}
