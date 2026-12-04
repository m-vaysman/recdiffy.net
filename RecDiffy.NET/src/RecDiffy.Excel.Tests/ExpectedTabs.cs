using RecDiffy.Excel.Tests.Support;

namespace RecDiffy.Excel.Tests;

internal static class ExpectedTabs
{
    public static IReadOnlyList<string> Of(ReportKind kind) => kind switch
    {
        ReportKind.ExceptionBlotter => ["BO1_ExceptionBlotter", "Result_Entries", "Result_Diffs", "Run_Info"],
        ReportKind.SideBySideCompare => ["BO2_SideBySideCompare", "Result_Entries", "Run_Info"],
        ReportKind.RawVsNormalized => ["BO3_RawVsNormalized", "Result_Entries", "Result_Diffs", "Run_Info"],
        ReportKind.LifecycleChains => ["BO4_LifecycleChains", "Result_Rows", "Run_Info"],
        ReportKind.Allocations => ["BO5_Allocations", "Result_Rows", "Run_Info"],
        ReportKind.CashLadder => ["BO6_CashLadder", "Result_Rows", "Run_Info"],
        ReportKind.ControlTotals => ["MO1_ControlTotals", "Result_Rows", "Engine_SideBySide", "Run_Info"],
        ReportKind.Scorecard => ["MO2_Scorecard", "Result_Entries", "Result_Rows", "Run_Info"],
        ReportKind.CascadeFunnel => ["MO3_CascadeFunnel", "Result_Rows", "Run_Info"],
        ReportKind.BreakHeatmap => ["MO4_BreakHeatmap", "Open_Items", "Run_Info"],
        ReportKind.Ageing => ["MO5_Ageing", "Open_Items", "Run_Info"],
        ReportKind.ToleranceUsage => ["MO6_ToleranceUsage", "Result_Diffs", "Run_Info"],
        ReportKind.AuditTrail => ["MO7_AuditTrail", "Run_Info"],
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
