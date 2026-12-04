using System.Globalization;
using RecDiffy.Results;

namespace RecDiffy.Tests;

// #217, case 3. Spec v3 §3.2: identical copies of a row are merged with the warning DuplicateRowCollapsed. §3.4: each
// diagnostic is written once, by the stage that owns it. §10.1: the same rows give the same "dispositions and diagnostic
// codes", and after an ID scramble "the results must be identical" (AC-7).
public class PackageLegCopyRowKeyTests
{
    private const string Profile = """
        {
          "formatVersion": 1,
          "profileId": "package-leg-copy-row-keys",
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
          "paths": [ { "id": "p", "route": { "rule": "route.all" }, "passes": [ { "id": "P1", "pass": "match.naturalKey", "key": ["Uti"] } ] } ]
        }
        """;

    private static readonly SourceMap<Row> Map = new SourceMap<Row>()
        .Text("Id", row => row.Id).Text("Link", row => row.Link).Text("Role", row => row.Role).Text("Uti", row => "UTI-1").Text("Cash", row => row.Cash);

    // The REC leg arrives twice, as two identical copies. Only the two legs' row keys differ between the runs.
    [Fact]
    public void The_warning_for_a_copied_leg_does_not_depend_on_row_keys()
    {
        var copiedLegSortsLast = Describe(Run(pay: "A", receive: "B"));
        var copiedLegSortsFirst = Describe(Run(pay: "B", receive: "A"));

        Assert.True(
            string.Equals(copiedLegSortsLast, copiedLegSortsFirst, StringComparison.Ordinal),
            $"copied leg's key sorts last: {copiedLegSortsLast} || copied leg's key sorts first: {copiedLegSortsFirst}");
    }

    // The warning stays on the copied leg. The pay leg has no copy and reports nothing.
    [Theory]
    [InlineData("A", "B")]
    [InlineData("B", "A")]
    public void Only_the_copied_leg_reports_DuplicateRowCollapsed(string pay, string receive)
    {
        Assert.Equal(
            "PAY Matched Valid []; REC Matched ValidWithWarnings [DuplicateRowCollapsed]; REC Matched ValidWithWarnings [DuplicateRowCollapsed]",
            Describe(Run(pay, receive)));
    }

    // One line per left row, named by its role, so the two runs compare leg for leg.
    private static string Describe((IReconciliationResult Result, Row[] Left) run) =>
        string.Join("; ", run.Result.Rows
            .Where(row => row.Row.Source == "left")
            .Select(row => $"{run.Left.First(leg => leg.Id == row.Row.RowKey).Role} {row.Disposition} {row.Validity} [{string.Join(",", row.Diagnostics.Select(diagnostic => diagnostic.Code).Order(StringComparer.Ordinal))}]")
            .Order(StringComparer.Ordinal));

    private static (IReconciliationResult Result, Row[] Left) Run(string pay, string receive)
    {
        Row[] left = [new(pay, "SWAP-1", "PAY", "100"), new(receive, "SWAP-1", "REC", "30"), new(receive, "SWAP-1", "REC", "30")];
        var result = Reconciler.Run(
            Reconciler.Compile(ProfileDocument.Parse(Profile), RuleRegistry.CreateCore()),
            RecordSources.FromObjects("left", left, Map),
            RecordSources.FromObjects("right", [new Row("R1", "", "", "70")], Map),
            ReferenceDataSet.Empty);
        return (result, left);
    }

    public sealed record Row(string Id, string Link, string Role, string Cash);
}
