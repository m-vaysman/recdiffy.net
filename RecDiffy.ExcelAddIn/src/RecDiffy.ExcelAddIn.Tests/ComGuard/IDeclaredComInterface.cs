using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using ExcelDna.Integration;
using ExcelDna.Integration.CustomUI;

namespace RecDiffy.ExcelAddIn.Tests.ComGuard;

[ComImport]
[Guid("6F1C2B0E-5D4A-4E7B-9C3D-2A1B0C9D8E7F")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IDeclaredComInterface;
