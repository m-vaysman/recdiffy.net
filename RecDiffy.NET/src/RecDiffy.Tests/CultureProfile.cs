using System.Globalization;
using RecDiffy.Rules;
using RecDiffy.RulePacks.Trading;

namespace RecDiffy.Tests;

// A one-key profile with a decimal and a date on each side. run, left and right splice reading declarations into the
// profile root and into sources.left and sources.right.
internal static class CultureProfile
{
    public static string Json(string run = "", string left = "", string right = "", string formats = "\"dd/MM/yyyy\"") => $$"""
        {
          "formatVersion": 1,
          "profileId": "declared-reading",
          "version": "1.0.0",
          {{run}}
          "sources": { "left": { "rowKey": "Id"{{left}} }, "right": { "rowKey": "Id"{{right}} } },
          "fields": [
            { "name": "Id", "type": "Identifier", "role": "Key" },
            { "name": "Quantity", "type": "Decimal", "scale": 2, "role": "Economic" },
            { "name": "Day", "type": "Date", "role": "Economic" }
          ],
          "normalization": {
            "left": {
              "identify": [ { "rule": "identifier.map", "from": "Id", "to": "Id", "scheme": "Id" } ],
              "parse": [ { "rule": "decimal.parse", "from": "Qty", "to": "Quantity" }, { "rule": "date.parse", "from": "Day", "to": "Day", "formats": [ {{formats}} ] } ]
            },
            "right": {
              "identify": [ { "rule": "identifier.map", "from": "Id", "to": "Id", "scheme": "Id" } ],
              "parse": [ { "rule": "decimal.parse", "from": "Qty", "to": "Quantity" }, { "rule": "date.parse", "from": "Day", "to": "Day", "formats": [ {{formats}} ] } ]
            }
          },
          "paths": [ { "id": "all", "route": { "rule": "route.all" }, "passes": [ { "id": "P1", "pass": "match.naturalKey", "key": [ "Id" ] } ] } ]
        }
        """;

    public static CompiledProfile Compile(string json, CultureInfo server) =>
        ProfileCompiler.Compile(ProfileDocument.Parse(json), RuleRegistry.CreateCore(), server).Profile
            ?? throw new InvalidOperationException("The profile did not compile.");

    public static IReconciliationResult Run(CompiledProfile profile, (string Id, string Qty, string Day) left, (string Id, string Qty, string Day) right)
    {
        var map = new SourceMap<(string Id, string Qty, string Day)>().Text("Id", row => row.Id).Text("Qty", row => row.Qty).Text("Day", row => row.Day);
        return Reconciler.Run(
            profile,
            RecordSources.FromObjects<(string Id, string Qty, string Day)>("left", [left], map),
            RecordSources.FromObjects<(string Id, string Qty, string Day)>("right", [right], map),
            ReferenceDataSet.Empty);
    }

    public static SideRules Rules(string culture, bool strictDateFormats = true) =>
        new(new RuleSettings(MidpointMode.ToEven, CultureInfo.GetCultureInfo(culture), strictDateFormats));
}
