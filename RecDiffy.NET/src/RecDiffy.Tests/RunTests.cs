using RecDiffy.Results;
using RecDiffy.Rules;

namespace RecDiffy.Tests;

public class RunTests
{
    [Fact]
    public void Matches_an_exact_pair_and_partitions_the_rows()
    {
        var profile = Reconciler.Compile(ProfileDocument.Parse(Profile), RuleRegistry.CreateCore());
        var result = Reconciler.Run(profile, Source("L1"), Source("R1"), ReferenceDataSet.Empty);

        var entry = Assert.Single(result.Entries);
        Assert.Equal(Alignment.Matched, entry.Alignment);
        Assert.Equal(FieldOutcome.Exact, entry.Outcome);
        Assert.Equal(Composition.OneToOne, entry.Composition);
        Assert.Equal(2, result.Rows.Length);
        Assert.All(result.Rows, row => Assert.Equal(Disposition.Matched, row.Disposition));
        Assert.Equal(entry.Id, result.Rows[0].EntryId);
    }

    [Fact]
    public void Keeps_the_group_id_when_the_rows_are_swapped()
    {
        var profile = Reconciler.Compile(ProfileDocument.Parse(Profile), RuleRegistry.CreateCore());
        var forward = Reconciler.Run(profile, Source("L1", "R1"), Source("R1", "L1"), ReferenceDataSet.Empty);
        var backward = Reconciler.Run(profile, Source("R1", "L1"), Source("L1", "R1"), ReferenceDataSet.Empty);

        Assert.Equal(forward.Entries[0].Id, backward.Entries[0].Id);
    }

    private static RecordSource Source(params string[] ids) =>
        RecordSources.FromObjects("book", ids.Select(id => Row(id)), Map());

    private static Dictionary<string, string> Row(string id) => new(StringComparer.Ordinal)
    {
        ["Id"] = id,
        ["Counterparty"] = "CITI",
        ["Instrument"] = "US1",
        ["TradeDate"] = "2025-06-12",
        ["Side"] = "BUY",
        ["Quantity"] = "100.00",
        ["Price"] = "2",
        ["NetCash"] = "200.00",
    };

    private static SourceMap<Dictionary<string, string>> Map() =>
        new SourceMap<Dictionary<string, string>>()
            .Text("Id", row => row["Id"])
            .Text("Counterparty", row => row["Counterparty"])
            .Text("Instrument", row => row["Instrument"])
            .Text("TradeDate", row => row["TradeDate"])
            .Text("Side", row => row["Side"])
            .Text("Quantity", row => row["Quantity"])
            .Text("Price", row => row["Price"])
            .Text("NetCash", row => row["NetCash"]);

    private const string Profile = """
        {
          "formatVersion": 1,
          "profileId": "sample",
          "version": "1.0.0",
          "sources": { "left": { "rowKey": "Id" }, "right": { "rowKey": "Id" } },
          "fields": [
            { "name": "Counterparty", "type": "Symbol", "role": "Key" },
            { "name": "Instrument", "type": "Symbol", "role": "Key" },
            { "name": "TradeDate", "type": "Date", "role": "Key" },
            { "name": "Side", "type": "Symbol", "role": "Key" },
            { "name": "Quantity", "type": "Decimal", "scale": 2, "role": "Economic" },
            { "name": "Price", "type": "Decimal", "scale": 6, "role": "Economic" },
            { "name": "NetCash", "type": "Decimal", "scale": 2, "role": "Economic" }
          ],
          "normalization": {
            "left": { "identify": [
              { "rule": "symbol.map", "from": "Counterparty", "to": "Counterparty" },
              { "rule": "symbol.map", "from": "Instrument", "to": "Instrument" },
              { "rule": "symbol.map", "from": "Side", "to": "Side" }
            ], "parse": [
              { "rule": "date.parse", "from": "TradeDate", "to": "TradeDate", "formats": ["yyyy-MM-dd"] },
              { "rule": "decimal.parse", "from": "Quantity", "to": "Quantity" },
              { "rule": "decimal.parse", "from": "Price", "to": "Price" },
              { "rule": "decimal.parse", "from": "NetCash", "to": "NetCash" }
            ] },
            "right": { "identify": [
              { "rule": "symbol.map", "from": "Counterparty", "to": "Counterparty" },
              { "rule": "symbol.map", "from": "Instrument", "to": "Instrument" },
              { "rule": "symbol.map", "from": "Side", "to": "Side" }
            ], "parse": [
              { "rule": "date.parse", "from": "TradeDate", "to": "TradeDate", "formats": ["yyyy-MM-dd"] },
              { "rule": "decimal.parse", "from": "Quantity", "to": "Quantity" },
              { "rule": "decimal.parse", "from": "Price", "to": "Price" },
              { "rule": "decimal.parse", "from": "NetCash", "to": "NetCash" }
            ] }
          },
          "paths": [ { "id": "trade", "route": { "rule": "route.all" }, "passes": [
            { "id": "P2", "pass": "match.naturalKey", "key": ["Counterparty", "Instrument", "TradeDate", "Side", "Quantity"] }
          ] } ]
        }
        """;
}
