using System.Globalization;
using RecDiffy.Results;

namespace RecDiffy.Tests;

// #220, N:1 groups. §5.3: a P3 group's projection follows §5.2's field rules, so a condition field the allocations
// disagree on is unknown with MembersDisagree.
public class GroupConditionFieldTests
{
    private const string Profile = """
        {
          "formatVersion": 1,
          "profileId": "group-condition-field",
          "version": "1.0.0",
          "culture": "",
          "sources": { "left": { "rowKey": "Id" }, "right": { "rowKey": "Id" } },
          "fields": [
            { "name": "Counterparty", "type": "Symbol", "role": "Key" },
            { "name": "AssetClass", "type": "Symbol", "role": "Text" },
            { "name": "Quantity", "type": "Decimal", "scale": 2, "role": "Economic" },
            { "name": "NetCash", "type": "Decimal", "scale": 2, "role": "Economic" }
          ],
          "normalization": {
            "left": {
              "identify": [ { "rule": "symbol.map", "from": "Cpty", "to": "Counterparty" }, { "rule": "symbol.map", "from": "Asset", "to": "AssetClass" } ],
              "parse": [ { "rule": "decimal.parse", "from": "Qty", "to": "Quantity" }, { "rule": "decimal.parse", "from": "Cash", "to": "NetCash" } ]
            },
            "right": {
              "identify": [ { "rule": "symbol.map", "from": "Cpty", "to": "Counterparty" }, { "rule": "symbol.map", "from": "Asset", "to": "AssetClass" } ],
              "parse": [ { "rule": "decimal.parse", "from": "Qty", "to": "Quantity" }, { "rule": "decimal.parse", "from": "Cash", "to": "NetCash" } ]
            }
          },
          "paths": [ {
            "id": "p", "route": { "rule": "route.all" },
            "passes": [ { "id": "P3", "pass": "match.groupSum", "many": "left", "block": ["Counterparty"], "conserve": ["Quantity"] } ],
            "diff": { "fields": { "NetCash": { "applicableWhen": { "field": "AssetClass", "equals": "Swap" } } } }
          } ]
        }
        """;

    private static readonly SourceMap<Row> Map = new SourceMap<Row>()
        .Text("Id", row => row.Id).Text("Cpty", row => "JPM").Text("Asset", row => row.Asset).Text("Qty", row => row.Qty).Text("Cash", row => row.Cash);

    [Fact]
    public void Allocations_that_disagree_on_a_condition_field_raise_MembersDisagree()
    {
        var result = Run([new("A1", "Swap", "50", "500"), new("A2", "Bond", "50", "500")]);

        Assert.All(result.Rows.Where(row => row.Row.Source == "left"), row =>
            Assert.Contains(row.Diagnostics, diagnostic => diagnostic is { Code: "MembersDisagree", Field: "AssetClass" }));
    }

    [Fact]
    public void Allocations_that_agree_on_a_condition_field_raise_nothing()
    {
        var result = Run([new("A1", "Swap", "50", "500"), new("A2", "Swap", "50", "500")]);

        Assert.Empty(result.Rows.SelectMany(row => row.Diagnostics));
    }

    private static IReconciliationResult Run(Row[] left) =>
        Reconciler.Run(
            Reconciler.Compile(ProfileDocument.Parse(Profile), RuleRegistry.CreateCore()),
            RecordSources.FromObjects("left", left, Map),
            RecordSources.FromObjects("right", [new Row("B1", "Swap", "100", "1000")], Map),
            ReferenceDataSet.Empty);

    public sealed record Row(string Id, string Asset, string Qty, string Cash);
}
