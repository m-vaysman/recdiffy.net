using System.Globalization;
using RecDiffy.Results;
using RecDiffy.RulePacks.Trading;

namespace RecDiffy.Tests;

// Profiles and runs for the Group A semantics fixes. A profile is built from ordinary strings, and every one declares
// a culture. A table is a header line and rows, comma separated, and an empty cell is a blank.
internal static class SemanticsGroupAHarness
{
    public const string KeyField = "{ \"name\": \"TradeId\", \"type\": \"Symbol\", \"role\": \"Key\" }";
    public const string KeyRule = "{ \"rule\": \"symbol.map\", \"from\": \"Ref\", \"to\": \"TradeId\" }";
    public const string NeverHolds = "{ \"field\": \"TradeId\", \"equals\": \"never\" }";

    public static string Field(string name, string type, string role, int? scale = null) =>
        scale is { } places
            ? "{ \"name\": \"" + name + "\", \"type\": \"" + type + "\", \"role\": \"" + role + "\", \"scale\": " + places.ToString(CultureInfo.InvariantCulture) + " }"
            : "{ \"name\": \"" + name + "\", \"type\": \"" + type + "\", \"role\": \"" + role + "\" }";

    public static string Symbol(string column, string field) => "{ \"rule\": \"symbol.map\", \"from\": \"" + column + "\", \"to\": \"" + field + "\" }";

    public static string Number(string column, string field) => "{ \"rule\": \"decimal.parse\", \"from\": \"" + column + "\", \"to\": \"" + field + "\" }";

    public static string Side(string[] identify, string[] parse) =>
        "{ \"identify\": [ " + string.Join(", ", identify) + " ], \"parse\": [ " + string.Join(", ", parse) + " ] }";

    public static string Profile(string[] fields, string side, string diffFields) =>
        "{ \"formatVersion\": 1, \"profileId\": \"semantics-a\", \"version\": \"1.0.0\", \"culture\": \"en-US\",\n"
        + "  \"sources\": { \"left\": { \"rowKey\": \"Id\" }, \"right\": { \"rowKey\": \"Id\" } },\n"
        + "  \"fields\": [ " + string.Join(", ", fields) + " ],\n"
        + "  \"normalization\": { \"left\": " + side + ", \"right\": " + side + " },\n"
        + "  \"paths\": [ { \"id\": \"all\", \"route\": { \"rule\": \"route.all\" },\n"
        + "    \"passes\": [ { \"id\": \"P1\", \"pass\": \"match.naturalKey\", \"key\": [ \"TradeId\" ] } ],\n"
        + "    \"diff\": { \"fields\": { " + diffFields + " } } } ]\n}";

    public static string[] TradeProfileFields =>
    [
        KeyField,
        "{ \"name\": \"Side\", \"type\": \"Symbol\", \"role\": \"Identity\" }",
        "{ \"name\": \"AssetClass\", \"type\": \"Symbol\", \"role\": \"Identity\" }",
        Field("Quantity", "Decimal", "Economic", 0),
        Field("Price", "Decimal", "Economic", 6),
        Field("Accrued", "Decimal", "Economic", 2),
        Field("Fees", "Decimal", "Economic", 2),
        Field("NetCash", "Decimal", "Economic", 2),
    ];

    public static string TradeSide => Side(
        [KeyRule, Symbol("Side", "Side"), Symbol("Kind", "AssetClass")],
        [Number("Qty", "Quantity"), Number("Px", "Price"), Number("Accrued", "Accrued"), Number("Fee", "Fees"), Number("Net", "NetCash")]);

    public const string TradeColumns = "Id,Ref,Side,Kind,Qty,Px,Accrued,Fee,Net";

    public const string NetCashDiff = "\"NetCash\": { \"tolerance\": { \"attributed\": \"trading.netCash\" } }";

    public static IReconciliationResult Run(string profileJson, string left, string right)
    {
        var compiled = Reconciler.Compile(ProfileDocument.Parse(profileJson), TradingRulePack.AddTo(RuleRegistry.CreateCore()));
        return Reconciler.Run(compiled, Source("left", left), Source("right", right), ReferenceDataSet.Empty);
    }

    // One line per entry: alignment/outcome, then its diffs ordered by field as Field:Outcome:Number:[AttributedTo].
    public static string Describe(IReconciliationResult result) =>
        string.Join(" || ", result.Entries.Select(entry => $"{entry.Alignment}/{entry.Outcome} " + string.Join(", ", entry.Diffs
            .OrderBy(diff => diff.Field.Name, StringComparer.Ordinal)
            .Select(diff => $"{diff.Field.Name}:{diff.Outcome}:{diff.Delta.Number.ToString(CultureInfo.InvariantCulture)}:[{string.Join("+", diff.AttributedTo)}]"))));

    public static FieldOutcome? OutcomeOf(IReconciliationResult result, string field) =>
        result.Entries.SelectMany(entry => entry.Diffs).Where(diff => diff.Field.Name == field).Select(diff => (FieldOutcome?)diff.Outcome).SingleOrDefault();

    private static RecordSource Source(string name, string table)
    {
        var lines = table.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var columns = lines[0].Split(',');
        var rows = lines.Skip(1).Select(line => line.Split(',')).ToArray();
        var map = columns.Select((column, index) => (column, index))
            .Aggregate(new SourceMap<string[]>(), (acc, pair) => acc.Text(pair.column, row => pair.index < row.Length ? row[pair.index] : ""));
        return RecordSources.FromObjects(name, rows, map);
    }
}
