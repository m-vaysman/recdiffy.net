using System.Runtime.InteropServices;
using ExcelDna.Integration.CustomUI;

namespace RecDiffy.ExcelAddIn.Tests.ComGuard;

internal sealed record ComApproval(string Site, string Api, string Link);
