using System.Globalization;
using RecDiffy.Results;

namespace RecDiffy.Tests;

// #220, raw columns. A condition can read a raw column. The package carries a raw column only when its legs agree on it
// (#217); legs that disagree on a raw column a condition reads raise MembersDisagree naming it.
public class PackageRawConditionColumnTests
{
    private const string Profile = """
        {
          "formatVersion": 1,
          "profileId": "package-raw-condition-column",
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

    [Fact]
    public void Legs_that_disagree_on_a_raw_column_a_condition_reads_raise_MembersDisagree_naming_it()
    {
        var result = Run([new("A", "SWAP-1", "PAY", "Swap", "100"), new("C", "SWAP-1", "REC", "Bond", "20")]);

        Assert.All(result.Rows.Where(row => row.Row.Source == "left"), row =>
            Assert.Contains(row.Diagnostics, diagnostic => diagnostic is { Code: "MembersDisagree", Field: "Asset" }));
    }

    [Fact]
    public void Legs_that_agree_on_a_raw_column_a_condition_reads_raise_nothing()
    {
        var result = Run([new("A", "SWAP-1", "PAY", "Swap", "100"), new("C", "SWAP-1", "REC", "Swap", "30")]);

        Assert.Empty(result.Rows.SelectMany(row => row.Diagnostics));
    }

    private static IReconciliationResult Run(Row[] left) =>
        Reconciler.Run(
            Reconciler.Compile(ProfileDocument.Parse(Profile), RuleRegistry.CreateCore()),
            RecordSources.FromObjects("left", left, Map),
            RecordSources.FromObjects("right", [new Row("R1", "", "", "Swap", "70")], Map),
            ReferenceDataSet.Empty);

    public sealed record Row(string Id, string Link, string Role, string Asset, string Cash);
}
