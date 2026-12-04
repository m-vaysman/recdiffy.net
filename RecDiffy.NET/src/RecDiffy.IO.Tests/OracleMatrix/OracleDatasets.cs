namespace RecDiffy.IO.Tests.OracleMatrix;

internal static class OracleDatasets
{
    private static string Dataset(string folder, string file) => Path.Combine(TestFiles.TestData, "trade-reconciliation-dataset", folder, file);

    private static string Fixture(string file) => Path.Combine(TestFiles.TestData, "trade-reconciliation-fixtures", file);

    public static OracleDataset Sonnet { get; } = new(
        "claude-sonnet-5.5",
        Dataset("claude-sonnet-5.5", "RecDiffy_Trade_Reconciliation_Dataset.xlsx"),
        Dataset("claude-sonnet-5.5", "RecDiffy_Hidden_Test_Oracle.json"),
        1,
        "Internal_Trade_ID",
        "Cpty_Report_ID",
        Oracles.Sonnet);

    public static OracleDataset Fixture20 { get; } = new(
        "fixture 2.0",
        Fixture("RecDiffy_Trade_Reconciliation_Dataset.xlsx"),
        Fixture("RecDiffy_Hidden_Test_Oracle.json"),
        1,
        "Internal_Trade_ID",
        "Cpty_Report_ID",
        Oracles.Fixture20);

    public static OracleDataset FixtureV1 { get; } = new(
        "fixture v1",
        Fixture("RecDiffy.NET-fixture-v1.xlsx"),
        Fixture("RecDiffy.NET-fixture-v1.xlsx"),
        1,
        "RowID",
        "RowID",
        Oracles.FixtureV1)
    {
        RightKeyReferences = [],
        Evidence = ["ExecutionRef"],
    };

    public static OracleDataset Opus { get; } = new(
        "claude-opus-5.5",
        Fixture("RecDiffy_Trade_Reconciliation_Dataset-claude-opus-5.5.xlsx"),
        Fixture("RecDiffy_Hidden_Test_Oracle-claude-opus-5.5.json"),
        1,
        "Internal_Trade_ID",
        "Cpty_Report_ID",
        Oracles.Opus);

    public static OracleDataset V2 { get; } = new(
        "fixture v2",
        Fixture("RecDiffy_BackOffice_Trade_Reconciliation_Dataset-v2.xlsx"),
        Fixture("RecDiffy_Hidden_Test_Oracle-v2.json"),
        4,
        "Internal_Trade_ID",
        "Cpty_Report_ID",
        Oracles.V2)
    {
        NotTrades = ["TOTAL (300 TRADES)", "TOTAL (200 LINES)"],
    };

    public static OracleDataset Qwen { get; } = new(
        "qwen-3.8",
        Dataset("qwen-3.8", "RecDiffy_Trade_Reconciliation_Dataset.xlsx"),
        Dataset("qwen-3.8", "RecDiffy_Hidden_Test_Oracle.json"),
        1,
        "Internal_Trade_ID",
        "Cpty_Report_ID",
        Oracles.Qwen);

    public static OracleDataset DeepSeek { get; } = new(
        "deepseek-v4-pro",
        Dataset("deepseek-v4-pro", "RecDiffy_Trade_Reconciliation_Dataset.xlsx"),
        Dataset("deepseek-v4-pro", "RecDiffy_Hidden_Test_Oracle.json"),
        1,
        "Internal_Trade_ID",
        "Cpty_Report_ID",
        Oracles.DeepSeek);

    public static IReadOnlyList<OracleDataset> All { get; } = [Sonnet, Fixture20, FixtureV1, Opus, V2, Qwen, DeepSeek];

    public static TheoryData<string> Names => [.. All.Select(dataset => dataset.Name)];

    public static OracleDataset Named(string name) => All.Single(dataset => dataset.Name == name);
}
