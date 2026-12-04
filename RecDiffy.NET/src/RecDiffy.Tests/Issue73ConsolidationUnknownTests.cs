using RecDiffy.Rules;

namespace RecDiffy.Tests;

// Issue 73, two places outside the rules that read a field that is not established as a definite answer in a format version 2 profile.
// Both are in closed code and were found by the sweep of the registered rules. Each test states the correct result and fails today.
public class Issue73ConsolidationUnknownTests
{
    private const string Profile = """
        {
          "formatVersion": 2,
          "profileId": "issue-73-consolidation",
          "version": "1.0.0",
          "culture": "en-US",
          "sources": { "left": { "rowKey": "Id", "columns": ["Id","Cpty","Ref","Qty"] }, "right": { "rowKey": "Id", "columns": ["Id","Cpty","Ref","Action","Target","Qty","Flag"] } },
          "fields": [
            { "name": "Counterparty", "type": "Symbol", "role": "Key" },
            { "name": "Ref", "type": "Identifier", "role": "Key" },
            { "name": "Gate", "type": "Symbol", "role": "Identity" },
            { "name": "EventAction", "type": "Symbol", "role": "Lifecycle" },
            { "name": "EventTarget", "type": "Text", "role": "Lifecycle" },
            { "name": "Quantity", "type": "Decimal", "scale": 2, "role": "Economic" }
          ],
          "normalization": {
            "left": {
              "identify": [ { "rule": "symbol.map", "from": "Cpty", "to": "Counterparty" }, { "rule": "identifier.map", "from": "Ref", "to": "Ref", "scheme": "ref" } ],
              "parse": [ { "rule": "decimal.parse", "from": "Qty", "to": "Quantity" } ]
            },
            "right": {
              "identify": [
                { "rule": "symbol.map", "from": "Cpty", "to": "Counterparty" },
                { "rule": "identifier.map", "from": "Ref", "to": "Ref", "scheme": "ref" },
                { "rule": "symbol.map", "from": "Flag", "to": "Gate", "when": { "field": "Ref", "equals": "NEVER" } },
                { "rule": "symbol.map", "from": "Action", "to": "EventAction", "when": { "field": "Gate", "equals": "Y" } },
                { "rule": "text.copy", "from": "Target", "to": "EventTarget" }
              ],
              "parse": [ { "rule": "decimal.parse", "from": "Qty", "to": "Quantity" } ]
            }
          },
          "consolidation": { "right": { "lifecycle": { "action": "EventAction", "target": "EventTarget", "scope": "Counterparty", "corrTarget": "CANC" } } },
          "paths": [ { "id": "p", "route": { "rule": "route.all" }, "passes": [ { "id": "P1", "pass": "match.naturalKey", "key": ["Ref"] } ] } ]
        }
        """;

    private static readonly SourceMap<Row> Map = new SourceMap<Row>()
        .Text("Id", row => row.Id).Text("Cpty", row => "ACME").Text("Ref", row => row.Ref)
        .Text("Action", row => row.Action).Text("Target", row => row.Target).Text("Qty", row => row.Qty).Text("Flag", row => "X");

    [Fact(Skip = "Open defect: Consolidation.ToEvent reads a lifecycle action that is unknown (ConditionUnknown) as no event, so a cancel whose action is not established cancels nothing and its target matches Exact.")]
    public void A_row_whose_lifecycle_action_is_unknown_is_not_treated_as_a_row_with_no_event()
    {
        var result = Reconciler.Run(
            Reconciler.Compile(ProfileDocument.Parse(Profile), RuleRegistry.CreateCore()),
            RecordSources.FromObjects("left", new Row[] { new("L1", "T1", "", "", "100") }, Map),
            RecordSources.FromObjects("right", new Row[] { new("E1", "T1", "NEW", "", "100"), new("E2", "C1", "CANC", "E1", "100") }, Map),
            ReferenceDataSet.Empty);
        Assert.DoesNotContain("Matched/Exact", result.Entries.Select(entry => entry.Alignment + "/" + entry.Outcome), StringComparer.Ordinal);
    }

    [Fact(Skip = "Open defect: MemberAgreement.Agree gives every empty cell one identity, so a blank the source states and an unknown agree, and the combined reason is the first member's, which depends on member order.")]
    public void Members_agree_on_a_field_only_when_both_are_blank_or_both_are_unknown()
    {
        var use = FieldUse.Everything;
        RowContext Row(EmptyReason reason) => RowContext.Create("M", Side.Left, new Dictionary<string, object?>(StringComparer.Ordinal))
            .Write("F", CanonicalCell.Null(FieldType.Decimal, reason), "seed", null, null);
        var blankFirst = new[] { Row(EmptyReason.BlankInSource), Row(EmptyReason.ConditionUnknown) };
        var unknownFirst = new[] { Row(EmptyReason.ConditionUnknown), Row(EmptyReason.BlankInSource) };
        var a = MemberAgreement.Agree(blankFirst, "F", use);
        var b = MemberAgreement.Agree(unknownFirst, "F", use);
        Assert.False(a);
        Assert.False(b);
    }

    private sealed record Row(string Id, string Ref, string Action, string Target, string Qty);
}
