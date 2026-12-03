namespace RecDiffy.Tests;

// sources.<side>.columns is part of the profile, so writing a parsed profile and reading it again keeps it: its order, an
// empty list, and the absence of a list on a side that declares none.
public class SemanticsGroupA8ProfileWriterColumnsTests
{
    private const string Declared = """
        {
          "formatVersion": 1,
          "profileId": "writer-columns",
          "version": "1.0.0",
          "culture": "",
          "sources": {
            "left": { "rowKey": "Id", "columns": ["Ref", "Id", "Amt"] },
            "right": { "rowKey": "Id" }
          },
          "fields": [
            { "name": "TradeId", "type": "Symbol", "role": "Key" },
            { "name": "Amount", "type": "Decimal", "scale": 2, "role": "Economic" }
          ],
          "normalization": {
            "left": {
              "identify": [ { "rule": "symbol.map", "from": "Ref", "to": "TradeId" } ],
              "parse": [ { "rule": "decimal.parse", "from": "Amt", "to": "Amount" } ]
            },
            "right": {
              "identify": [ { "rule": "symbol.map", "from": "Ref", "to": "TradeId" } ],
              "parse": [ { "rule": "decimal.parse", "from": "Amt", "to": "Amount" } ]
            }
          },
          "paths": [ {
            "id": "p", "route": { "rule": "route.all" },
            "passes": [ { "id": "K", "pass": "match.naturalKey", "key": ["TradeId"] } ]
          } ]
        }
        """;

    private static readonly RuleRegistry Registry = RuleRegistry.CreateCore();

    [Fact]
    public void A_declared_list_survives_a_round_trip_in_order()
    {
        var document = ProfileDocument.Parse(Declared);

        var reread = ProfileDocument.Parse(document.ToJson());

        Assert.Equal(["Ref", "Id", "Amt"], reread.SourceColumns["left"]);
        Assert.False(reread.SourceColumns.ContainsKey("right"));
        Assert.Equal(document.ToJson(), reread.ToJson());
        Assert.Equal(document.ToJson(indented: false), ProfileDocument.Parse(document.ToJson(indented: false)).ToJson(indented: false));
    }

    [Fact]
    public void An_empty_list_stays_empty_and_an_absent_one_stays_absent()
    {
        var empty = Declared.Replace("\"columns\": [\"Ref\", \"Id\", \"Amt\"]", "\"columns\": []", StringComparison.Ordinal);
        Assert.False(string.Equals(empty, Declared, StringComparison.Ordinal));

        var reread = ProfileDocument.Parse(ProfileDocument.Parse(empty).ToJson());

        Assert.Empty(reread.SourceColumns["left"]);
        Assert.False(reread.SourceColumns.ContainsKey("right"));

        var none = Declared.Replace(", \"columns\": [\"Ref\", \"Id\", \"Amt\"]", "", StringComparison.Ordinal);
        Assert.Empty(ProfileDocument.Parse(ProfileDocument.Parse(none).ToJson()).SourceColumns);
        Assert.DoesNotContain("\"columns\":", ProfileDocument.Parse(none).ToJson(), StringComparison.Ordinal);
    }

    [Fact]
    public void A_side_that_declares_only_columns_is_written()
    {
        var json = Declared.Replace("\"right\": { \"rowKey\": \"Id\" }", "\"right\": { \"columns\": [\"Ref\"] }", StringComparison.Ordinal);

        var reread = ProfileDocument.Parse(ProfileDocument.Parse(json).ToJson());

        Assert.Equal(["Ref"], reread.SourceColumns["right"]);
    }

    [Fact]
    public void A_builder_started_from_a_document_keeps_the_list()
    {
        var document = ProfileDocument.Parse(Declared);

        var built = ProfileBuilder.From(document).Build(Registry);

        Assert.True(built.Succeeded);
        Assert.Equal(["Ref", "Id", "Amt"], built.Document.SourceColumns["left"]);
        Assert.False(built.Document.SourceColumns.ContainsKey("right"));
        Assert.Equal(document.ToJson(), built.Document.ToJson());
    }
}
