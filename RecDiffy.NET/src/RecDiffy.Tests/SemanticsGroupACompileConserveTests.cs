using RecDiffy.Results;

namespace RecDiffy.Tests;

// A conserved field is summed by match.groupSum, so it has to be a number. The group search reads the number of any
// conserved cell, so a Date, Symbol or Text field reads as 0 and unrelated rows form a group.
public class SemanticsGroupACompileConserveTests
{
    private const string Profile = """
        {
          "formatVersion": 1,
          "profileId": "conserve-field-type",
          "version": "1.0.0",
          "culture": "",
          "sources": { "left": { "rowKey": "Id" }, "right": { "rowKey": "Id" } },
          "fields": [
            { "name": "Instrument", "type": "Symbol", "role": "Key" },
            { "name": "TradeDate", "type": "Date", "role": "Economic" },
            { "name": "Quantity", "type": "Decimal", "scale": 0, "role": "Economic" }
          ],
          "normalization": {
            "left": {
              "identify": [ { "rule": "symbol.map", "from": "Sym", "to": "Instrument" } ],
              "parse": [
                { "rule": "date.parse", "from": "Date", "to": "TradeDate", "formats": ["yyyy-MM-dd"] },
                { "rule": "decimal.parse", "from": "Qty", "to": "Quantity" }
              ]
            },
            "right": {
              "identify": [ { "rule": "symbol.map", "from": "Sym", "to": "Instrument" } ],
              "parse": [
                { "rule": "date.parse", "from": "Date", "to": "TradeDate", "formats": ["yyyy-MM-dd"] },
                { "rule": "decimal.parse", "from": "Qty", "to": "Quantity" }
              ]
            }
          },
          "paths": [ {
            "id": "p", "route": { "rule": "route.all" },
            "passes": [ { "id": "G1", "pass": "match.groupSum", "many": "left", "block": ["Instrument"], "conserve": ["Quantity"] } ]
          } ]
        }
        """;

    [Fact]
    public void A_decimal_conserve_field_compiles() =>
        Assert.NotNull(Reconciler.Compile(ProfileDocument.Parse(Profile), RuleRegistry.CreateCore()));

    [Fact]
    public void A_date_conserve_field_is_rejected()
    {
        var changed = Profile.Replace("\"conserve\": [\"Quantity\"]", "\"conserve\": [\"TradeDate\"]", StringComparison.Ordinal);
        Assert.False(string.Equals(Profile, changed, StringComparison.Ordinal));

        var failure = Assert.Throws<ProfileCompileException>(() => Reconciler.Compile(ProfileDocument.Parse(changed), RuleRegistry.CreateCore()));

        Assert.Equal(
            new ProfileError("InvalidParameter", "Pass 'G1' conserves 'TradeDate', which is a Date field. A conserved field must be Decimal."),
            Assert.Single(failure.Errors));
    }

    [Fact]
    public void A_symbol_conserve_field_is_rejected()
    {
        var changed = Profile.Replace("\"conserve\": [\"Quantity\"]", "\"conserve\": [\"Quantity\", \"Instrument\"]", StringComparison.Ordinal);

        var failure = Assert.Throws<ProfileCompileException>(() => Reconciler.Compile(ProfileDocument.Parse(changed), RuleRegistry.CreateCore()));

        Assert.Equal("InvalidParameter", Assert.Single(failure.Errors).Code);
    }
}
