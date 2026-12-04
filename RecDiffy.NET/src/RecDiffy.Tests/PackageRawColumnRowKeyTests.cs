using System.Globalization;
using RecDiffy.Results;

namespace RecDiffy.Tests;

// #217, case 2. Spec v3 §10.1: "No decision reads RowKey", and after an ID scramble "the results must be identical"
// (AC-7). §5.2: "No value ever comes from 'the first row'", and "the profile says which leg counts, and row order never
// does."
public class PackageRawColumnRowKeyTests
{
    private const string Profile = """
        {
          "formatVersion": 1,
          "profileId": "package-raw-column-row-keys",
          "version": "1.0.0",
          "culture": "",
          "sources": { "left": { "rowKey": "Id" }, "right": { "rowKey": "Id" } },
          "fields": [
            { "name": "PackageRef", "type": "Text", "role": "Package" },
            { "name": "LegRole", "type": "Symbol", "role": "Package" },
            { "name": "Uti", "type": "Identifier", "role": "Key" },
            { "name": "NetCash", "type": "Decimal", "scale": 2, "role": "Economic" }
          ],
          "normalization": {
            "left": {
              "identify": [
                { "rule": "text.copy", "from": "Link", "to": "PackageRef" },
                { "rule": "symbol.map", "from": "Role", "to": "LegRole" },
                { "rule": "identifier.map", "from": "Uti", "to": "Uti", "scheme": "uti" }
              ],
              "parse": [ { "rule": "decimal.parse", "from": "Cash", "to": "NetCash" } ]
            },
            "right": {
              "identify": [ { "rule": "identifier.map", "from": "Uti", "to": "Uti", "scheme": "uti" } ],
              "parse": [ { "rule": "decimal.parse", "from": "Cash", "to": "NetCash" } ]
            }
          },
          "consolidation": { "left": { "packages": [ { "link": "PackageRef", "role": "LegRole", "requiredRoles": ["PAY", "REC"], "aggregate": { "NetCash": "DifferenceByRole(PAY,REC)" } } ] } },
          "paths": [ {
            "id": "p", "route": { "rule": "route.all" },
            "passes": [ { "id": "P1", "pass": "match.naturalKey", "key": ["Uti"] } ],
            "diff": { "fields": { "NetCash": { "applicableWhen": { "field": "Asset", "equals": "Swap" } } } }
          } ]
        }
        """;

    private static readonly SourceMap<Row> Map = new SourceMap<Row>()
        .Text("Id", row => row.Id).Text("Link", row => row.Link).Text("Role", row => row.Role)
        .Text("Uti", row => "UTI-1").Text("Asset", row => row.Asset).Text("Cash", row => row.Cash);

    // The pay leg says Swap and the receive leg says Bond in the raw Asset column, which the NetCash condition reads.
    // The package nets to 100 - 20 = 80 against the street's 70. Swapping the two legs' row keys is an ID scramble.
    [Fact]
    public void A_condition_on_a_raw_column_of_a_package_does_not_depend_on_row_keys()
    {
        var original = Describe(Run([new("A", "SWAP-1", "PAY", "Swap", "100"), new("C", "SWAP-1", "REC", "Bond", "20")]));
        var scrambled = Describe(Run([new("C", "SWAP-1", "PAY", "Swap", "100"), new("A", "SWAP-1", "REC", "Bond", "20")]));

        Assert.True(string.Equals(original, scrambled, StringComparison.Ordinal), $"original: {original} || scrambled: {scrambled}");
    }

    // The legs disagree on Asset, so the package does not carry it, and neither side holds Swap: NetCash is not compared.
    [Fact]
    public void A_raw_column_the_legs_disagree_on_is_unknown_on_the_package()
    {
        var result = Run([new("A", "SWAP-1", "PAY", "Swap", "100"), new("C", "SWAP-1", "REC", "Bond", "20")]);

        Assert.Equal("Matched/Exact []", Describe(result));
        Assert.All(result.Rows.Where(row => row.Row.Source == "left"), row => Assert.Null(result.Raw(row.Row, "Asset")));
    }

    // When the legs agree on Asset, the package carries it, and the condition holds.
    [Fact]
    public void A_raw_column_the_legs_agree_on_is_carried_by_the_package()
    {
        var result = Run([new("A", "SWAP-1", "PAY", "Swap", "100"), new("C", "SWAP-1", "REC", "Swap", "20")]);

        Assert.Equal("Matched/Break [NetCash:Break:-10]", Describe(result));
        Assert.All(result.Rows.Where(row => row.Row.Source == "left"), row => Assert.Equal("Swap", result.Raw(row.Row, "Asset")));
    }

    private static string Describe(IReconciliationResult result) =>
        string.Join(" || ", result.Entries.Select(entry =>
            $"{entry.Alignment}/{entry.Outcome} [{string.Join(", ", entry.Diffs.Select(diff => $"{diff.Field.Name}:{diff.Outcome}:{diff.Delta.Number.ToString(CultureInfo.InvariantCulture)}"))}]"));

    private static IReconciliationResult Run(Row[] left) =>
        Reconciler.Run(
            Reconciler.Compile(ProfileDocument.Parse(Profile), RuleRegistry.CreateCore()),
            RecordSources.FromObjects("left", left, Map),
            RecordSources.FromObjects("right", [new Row("R1", "", "", "Bond", "70")], Map),
            ReferenceDataSet.Empty);

    public sealed record Row(string Id, string Link, string Role, string Asset, string Cash);
}
