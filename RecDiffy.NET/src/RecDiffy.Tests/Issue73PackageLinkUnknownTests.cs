using RecDiffy.Results;
using RecDiffy.Rules;

namespace RecDiffy.Tests;

// Issue 73, a place outside the rules that reads a field that is not established as a definite answer in a format version 2
// profile. It is in closed code (Packages.Pack reads the link through Display) and was found by a review's run. The test states
// the correct result and fails today.
public class Issue73PackageLinkUnknownTests
{
    // The first leg pays, the second receives. The link is written only for a row whose Gate is Y.
    private const string Profile = """
        {
          "formatVersion": 2,
          "profileId": "issue-73-package",
          "version": "1.0.0",
          "culture": "en-US",
          "sources": { "left": { "rowKey": "Id", "columns": ["Id","Link","Role","Ref","Qty","Flag"] }, "right": { "rowKey": "Id", "columns": ["Id","Ref","Qty"] } },
          "fields": [
            { "name": "PackageRef", "type": "Text", "role": "Package" },
            { "name": "LegRole", "type": "Symbol", "role": "Package" },
            { "name": "Ref", "type": "Identifier", "role": "Key" },
            { "name": "Gate", "type": "Symbol", "role": "Identity" },
            { "name": "Quantity", "type": "Decimal", "scale": 2, "role": "Economic" }
          ],
          "normalization": {
            "left": {
              "identify": [
                { "rule": "symbol.map", "from": "Flag", "to": "Gate" },
                { "rule": "text.copy", "from": "Link", "to": "PackageRef", "when": { "field": "Gate", "equals": "Y" } },
                { "rule": "symbol.map", "from": "Role", "to": "LegRole" },
                { "rule": "identifier.map", "from": "Ref", "to": "Ref", "scheme": "ref" }
              ],
              "parse": [ { "rule": "decimal.parse", "from": "Qty", "to": "Quantity" } ]
            },
            "right": {
              "identify": [ { "rule": "identifier.map", "from": "Ref", "to": "Ref", "scheme": "ref" } ],
              "parse": [ { "rule": "decimal.parse", "from": "Qty", "to": "Quantity" } ]
            }
          },
          "consolidation": { "left": { "packages": [ { "link": "PackageRef", "role": "LegRole", "requiredRoles": ["PAY"], "aggregate": { "Quantity": "Sum", "Ref": "FromRole(PAY)" } } ] } },
          "paths": [ { "id": "p", "route": { "rule": "route.all" }, "passes": [ { "id": "P1", "pass": "match.naturalKey", "key": ["Ref"] } ] } ]
        }
        """;

    private sealed record Leg(string Id, string Link, string Role, string Ref, string Qty, string Flag);

    private sealed record Line(string Id, string Ref, string Qty);

    private static readonly SourceMap<Leg> Legs = new SourceMap<Leg>()
        .Text("Id", row => row.Id).Text("Link", row => row.Link).Text("Role", row => row.Role).Text("Ref", row => row.Ref).Text("Qty", row => row.Qty).Text("Flag", row => row.Flag);

    private static readonly SourceMap<Line> Lines = new SourceMap<Line>()
        .Text("Id", row => row.Id).Text("Ref", row => row.Ref).Text("Qty", row => row.Qty);

    private static string[] Run(Leg second) =>
    [
        .. Reconciler.Run(
            Reconciler.Compile(ProfileDocument.Parse(Profile), RuleRegistry.CreateCore()),
            RecordSources.FromObjects("left", new[] { new Leg("L1", "PLK-1", "PAY", "T1", "60", "Y"), second }, Legs),
            RecordSources.FromObjects("right", new[] { new Line("R1", "T1", "60") }, Lines),
            ReferenceDataSet.Empty).Entries.Select(entry => entry.Alignment + "/" + entry.Outcome),
    ];

    // The control: both legs are linked PLK-1, so the package totals 100 and the right row of 60 breaks.
    [Fact]
    public void Two_legs_that_are_linked_make_one_package_that_breaks_against_a_smaller_right_row()
    {
        var entries = Run(new Leg("L2", "PLK-1", "REC", "T2", "40", "Y"));

        Assert.Equal(["Matched/Break"], entries, StringComparer.Ordinal);
    }

    [Fact(Skip = "Open defect: Packages.Pack reads a link that is unknown (ConditionUnknown) as no link, so the leg is left out of its package and the rest of the package matches Exact while the leg is LeftOnly.")]
    public void A_leg_whose_package_link_is_unknown_does_not_leave_the_rest_of_the_package_matched_exact()
    {
        var entries = Run(new Leg("L2", "PLK-1", "REC", "T2", "40", ""));

        Assert.DoesNotContain("Matched/Exact", entries, StringComparer.Ordinal);
    }
}
