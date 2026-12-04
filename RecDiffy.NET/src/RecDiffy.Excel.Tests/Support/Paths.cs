using System.Globalization;
using RecDiffy.RulePacks.Trading;
using RecDiffy.Tests.Acceptance;

namespace RecDiffy.Excel.Tests.Support;

internal static class Paths
{
    public static string Repo { get; } = FindRepo();

    public static string Specs => Path.Combine(Repo, "RecDiffy.NET", "docs", "report-specs");

    public static string Scratch(string name)
    {
        var path = Path.Combine(Path.GetTempPath(), "recdiffy-excel-tests", name, Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(path);
        return path;
    }

    private static string FindRepo()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && File.Exists(Path.Combine(dir.FullName, "RecDiffy.NET", "test-data", "trade-reconciliation-fixtures", "RecDiffy.NET-fixture-v1.xlsx")) is false)
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("repo root");
    }
}
