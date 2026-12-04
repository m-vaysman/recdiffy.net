using System.Collections.Immutable;
using RecDiffy.Results;
using RecDiffy.Rules;

namespace RecDiffy.Tests;

// Issue 73, the attribution input contract, at the gate and not in any one attribution. The attribution here explains every
// difference it is asked about and checks no input itself, so what keeps a difference unexplained is the engine's gate alone:
// a term the profile did not compare must be the same on both sides, and a value that selects the formula must be the same
// too. Every profile declares a culture, and both format versions are run.
public class Issue73AttributionGateTests
{
    private const string AttributionName = "test.explainsAll";

    // The members after formatVersion, which the code writes, so no text here is a whole profile for the repository corpus to read.
    private static string Profile(int version, string grossDiff) => "{ \"formatVersion\": " + version.ToString(System.Globalization.CultureInfo.InvariantCulture) + "," + """
          "profileId": "attribution-gate",
          "version": "1.0.0",
          "culture": "en-US",
          "sources": { "left": { "rowKey": "Id", "columns": [ "Id", "Ref", "Gross", "Net", "Kind" ] }, "right": { "rowKey": "Id", "columns": [ "Id", "Ref", "Gross", "Net", "Kind" ] } },
          "fields": [
            { "name": "Ref", "type": "Identifier", "role": "Key" },
            { "name": "Gross", "type": "Decimal", "scale": 2, "role": "Economic" },
            { "name": "Net", "type": "Decimal", "scale": 2, "role": "Economic" },
            { "name": "Kind", "type": "Symbol", "role": "Identity" }
          ],
          "normalization": {
            "left": {
              "identify": [ { "rule": "identifier.map", "from": "Ref", "to": "Ref", "scheme": "ref" }, { "rule": "symbol.map", "from": "Kind", "to": "Kind" } ],
              "parse": [ { "rule": "decimal.parse", "from": "Gross", "to": "Gross" }, { "rule": "decimal.parse", "from": "Net", "to": "Net" } ]
            },
            "right": {
              "identify": [ { "rule": "identifier.map", "from": "Ref", "to": "Ref", "scheme": "ref" }, { "rule": "symbol.map", "from": "Kind", "to": "Kind" } ],
              "parse": [ { "rule": "decimal.parse", "from": "Gross", "to": "Gross" }, { "rule": "decimal.parse", "from": "Net", "to": "Net" } ]
            }
          },
          "paths": [ {
            "id": "p", "route": { "rule": "route.all" },
            "passes": [ { "id": "P1", "pass": "match.naturalKey", "key": ["Ref"] } ],
            "diff": { "fields": { @GROSS@ "Net": { "tolerance": { "attributed": "test.explainsAll" } } } }
          } ]
        }
        """.Replace("@GROSS@", grossDiff, StringComparison.Ordinal);

    // Gross is a listed field of the path whose condition never holds, so it is not compared.
    private const string GrossSkipped = "\"Gross\": { \"applicableWhen\": { \"field\": \"Kind\", \"equals\": \"Never\" } },";

    private const string GrossCompared = "\"Gross\": { \"tolerance\": { \"absolute\": 1 } },";

    private static readonly SourceMap<Row> Map = new SourceMap<Row>()
        .Text("Id", row => row.Id).Text("Ref", row => "T1").Text("Gross", row => row.Gross).Text("Net", row => row.Net).Text("Kind", row => row.Kind);

    private static readonly RuleRegistry Registry = RuleRegistry.CreateCore()
        .RegisterAttribution(new ExplainsAll())
        .DeclareAttributionInputs(AttributionName, AttributionInputs.Of(["Gross"], ["Kind"]));

    private static FieldOutcome? NetOutcome(int version, string grossDiff, Row left, Row right)
    {
        var result = Reconciler.Run(
            Reconciler.Compile(ProfileDocument.Parse(Profile(version, grossDiff)), Registry),
            RecordSources.FromObjects("left", [left], Map),
            RecordSources.FromObjects("right", [right], Map),
            ReferenceDataSet.Empty);
        return Assert.Single(result.Entries).Diffs.Where(diff => diff.Field.Name == "Net").Select(diff => (FieldOutcome?)diff.Outcome).SingleOrDefault();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_difference_is_explained_when_every_input_is_the_same_on_both_sides(int version) =>
        Assert.Equal(FieldOutcome.WithinTolerance, NetOutcome(version, "", new("L1", "1000", "990", "Bond"), new("R1", "1000", "995", "Bond")));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_value_that_selects_the_formula_must_be_the_same_on_both_sides(int version) =>
        Assert.Equal(FieldOutcome.Break, NetOutcome(version, "", new("L1", "1000", "990", "Bond"), new("R1", "1000", "995", "Equity")));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_term_the_profile_did_not_compare_must_be_the_same_on_both_sides(int version) =>
        Assert.Equal(FieldOutcome.Break, NetOutcome(version, GrossSkipped, new("L1", "1000", "990", "Bond"), new("R1", "1001", "995", "Bond")));

    // Format version 1 keeps the release's reading: a root that is not compared leaves the explanation unavailable (D15).
    [Theory]
    [InlineData(1, FieldOutcome.Break)]
    [InlineData(2, FieldOutcome.WithinTolerance)]
    public void A_term_the_profile_did_not_compare_may_differ_in_spelling_only(int version, FieldOutcome expected) =>
        Assert.Equal(expected, NetOutcome(version, GrossSkipped, new("L1", "1000", "990", "Bond"), new("R1", "1000.00", "995", "Bond")));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_term_the_profile_compared_and_accepted_does_not_stop_the_explanation(int version) =>
        Assert.Equal(FieldOutcome.WithinTolerance, NetOutcome(version, GrossCompared, new("L1", "1000", "990", "Bond"), new("R1", "1001", "995", "Bond")));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_term_the_profile_compared_and_did_not_accept_keeps_the_break(int version) =>
        Assert.Equal(FieldOutcome.Break, NetOutcome(version, GrossCompared, new("L1", "1000", "990", "Bond"), new("R1", "1005", "995", "Bond")));

    public sealed record Row(string Id, string Gross, string Net, string Kind);

    // Explains whatever it is asked, and reads no input of its own.
    private sealed class ExplainsAll : IAttribution
    {
        public string Name => AttributionName;

        public ImmutableArray<string> Roots { get; } = ["Gross"];

        public AttributionStage Stage => AttributionStage.Finished;

        public bool Explains(RowContext left, RowContext right, FieldDeclaration field, decimal delta, MidpointMode midpoint) => true;

        public FieldOutcome Outcome(RootOutcomes roots) =>
            roots.Moved("Gross") && roots.Of("Gross") is FieldOutcome.Break ? FieldOutcome.Break : FieldOutcome.WithinTolerance;

        public ImmutableArray<string> AttributedTo(RootOutcomes roots) => [.. Roots.Where(roots.Moved)];
    }
}
