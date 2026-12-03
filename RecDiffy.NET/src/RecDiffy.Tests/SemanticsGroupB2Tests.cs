using System.Collections.Immutable;
using RecDiffy.Results;
using RecDiffy.Rules;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// B2. A matched entry states what was compared: how many fields, how many were measured, and each compared field that is
// not a plain agreement of two established values and is not already one of the entry's differences. The outcome and the
// differences are the ones the engine reported before.
public class SemanticsGroupB2Tests
{
    private const string Columns = "Id,Ref,Fee";

    private static string FeeProfile() => Profile([KeyField, Field("Fees", "Decimal", "Economic", 2)], Side([KeyRule], [Number("Fee", "Fees")]), "");

    private static ResultEntry Matched(IReconciliationResult result) => Assert.Single(result.Entries, entry => entry.Alignment == Alignment.Matched);

    // One line per item: Field:State:Left:Right, plus the attribution and its roots when there is one.
    private static string Dump(ResultEntry entry) =>
        string.Join(
            " | ",
            entry.Evidence.Select(item =>
                $"{item.Field.Name}:{item.State}:{item.Left}:{item.Right}" + (item.Attribution.Value.Length == 0 ? "" : $":{item.Attribution.Value}[{string.Join("+", item.AttributedTo)}]")));

    [Fact]
    public void A_field_blank_in_the_source_on_both_sides_is_listed_and_the_outcome_is_still_exact()
    {
        var entry = Matched(Run(FeeProfile(), Columns + "\nL1,T1,", Columns + "\nR1,T1,"));

        Assert.Equal(FieldOutcome.Exact, entry.Outcome);
        Assert.Empty(entry.Diffs);
        Assert.Equal("Fees:BlankOnBoth:BlankInSource:BlankInSource", Dump(entry));
        Assert.Equal((2, 2), (entry.FieldsCompared, entry.FieldsMeasured));
    }

    private static string DerivedFees()
    {
        var derived = "{ \"identify\": [ " + string.Join(", ", KeyRule, Symbol("Side", "Side"), Symbol("Kind", "AssetClass")) + " ], \"parse\": [ "
            + string.Join(", ", Number("Qty", "Quantity"), Number("Px", "Price"), Number("Accrued", "Accrued"), Number("Net", "NetCash"))
            + " ], \"derive\": [ { \"rule\": \"fees.inferFromNet\", \"to\": \"Fees\" } ] }";
        return Profile(TradeProfileFields, derived, "");
    }

    private const string TradeHeader = "Id,Ref,Side,Kind,Qty,Px,Accrued,Net";

    [Fact]
    public void A_field_a_rule_emptied_on_both_sides_is_unknown_on_both_with_the_reasons_and_the_outcome_is_still_exact()
    {
        var entry = Matched(Run(DerivedFees(), TradeHeader + "\nL1,T1,BUY,Bond,100,99.5,1.00,", TradeHeader + "\nR1,T1,BUY,Bond,100,99.5,1.00,"));

        Assert.Equal(FieldOutcome.Exact, entry.Outcome);
        Assert.Empty(entry.Diffs);
        Assert.Equal("Fees:UnknownOnBoth:ErasedByRule:ErasedByRule | NetCash:BlankOnBoth:BlankInSource:BlankInSource", Dump(entry));
        Assert.Equal((6, 6), (entry.FieldsCompared, entry.FieldsMeasured));
    }

    [Fact]
    public void A_field_empty_on_both_sides_for_different_reasons_is_unknown_on_both()
    {
        var neverWritten = Profile([KeyField, Field("Fees", "Decimal", "Economic", 2)], Side([KeyRule], []), "");

        var entry = Matched(Run(neverWritten, Columns + "\nL1,T1,", Columns + "\nR1,T1,"));

        Assert.Equal("Fees:UnknownOnBoth:NeverWritten:NeverWritten", Dump(entry));
        Assert.Equal(FieldOutcome.Exact, entry.Outcome);
    }

    private static string ConditionProfile() => Profile(
        [KeyField, "{ \"name\": \"AssetClass\", \"type\": \"Symbol\", \"role\": \"Identity\" }", Field("Amount", "Decimal", "Economic", 2)],
        Side([KeyRule, Symbol("Kind", "AssetClass")], [Number("Amount", "Amount")]),
        "\"Amount\": { \"applicableWhen\": { \"field\": \"AssetClass\", \"equals\": \"Bond\" } }");

    [Fact]
    public void A_field_skipped_by_its_applicableWhen_is_listed_and_not_measured()
    {
        var entry = Matched(Run(ConditionProfile(), "Id,Ref,Kind,Amount\nL1,T1,Swap,1.00", "Id,Ref,Kind,Amount\nR1,T1,Swap,999.00"));

        Assert.Equal(FieldOutcome.Exact, entry.Outcome);
        Assert.Empty(entry.Diffs);
        Assert.Equal("Amount:SkippedByCondition:NotEmpty:NotEmpty", Dump(entry));
        Assert.Equal((2, 1), (entry.FieldsCompared, entry.FieldsMeasured));
    }

    [Fact]
    public void A_field_whose_condition_holds_is_measured_and_not_listed()
    {
        var entry = Matched(Run(ConditionProfile(), "Id,Ref,Kind,Amount\nL1,T1,Bond,1.00", "Id,Ref,Kind,Amount\nR1,T1,Bond,999.00"));

        Assert.Equal(FieldOutcome.Break, entry.Outcome);
        Assert.Equal("", Dump(entry));
        Assert.Equal((2, 2), (entry.FieldsCompared, entry.FieldsMeasured));
    }

    private const string ExplainedProfile = """
        {
          "formatVersion": 1, "profileId": "semantics-b2-explained", "version": "1.0.0", "culture": "en-US",
          "sources": { "left": { "rowKey": "Id" }, "right": { "rowKey": "Id" } },
          "fields": [
            { "name": "Ref", "type": "Identifier", "role": "Key" },
            { "name": "Fee", "type": "Decimal", "scale": 2, "role": "Economic" },
            { "name": "Gross", "type": "Decimal", "scale": 2, "role": "Economic" }
          ],
          "normalization": {
            "left": { "identify": [ { "rule": "identifier.map", "from": "Ref", "to": "Ref", "scheme": "ref" } ], "parse": [ { "rule": "decimal.parse", "from": "Gross", "to": "Gross" }, { "rule": "decimal.parse", "from": "Fee", "to": "Fee" } ] },
            "right": { "identify": [ { "rule": "identifier.map", "from": "Ref", "to": "Ref", "scheme": "ref" } ], "parse": [ { "rule": "decimal.parse", "from": "Gross", "to": "Gross" }, { "rule": "decimal.parse", "from": "Fee", "to": "Fee" } ] }
          },
          "paths": [ {
            "id": "p", "route": { "rule": "route.all" },
            "passes": [ { "id": "P1", "pass": "match.naturalKey", "key": ["Ref"] } ],
            "diff": { "fields": { "Gross": { "tolerance": { "absolute": 1 } }, "Fee": { "attributed": "test.feeAbsorbed" } } }
          } ]
        }
        """;

    // A registered attribution that settles the field it explains as Exact.
    private sealed class FeeAbsorbedAttribution : IAttribution
    {
        public string Name => "test.feeAbsorbed";

        public ImmutableArray<string> Roots { get; } = ["Gross"];

        public AttributionStage Stage => AttributionStage.Measured;

        public bool Explains(RowContext left, RowContext right, FieldDeclaration field, decimal delta, MidpointMode midpoint) => true;

        public FieldOutcome Outcome(RootOutcomes roots) => FieldOutcome.Exact;

        public ImmutableArray<string> AttributedTo(RootOutcomes roots) => [.. Roots.Where(roots.Moved)];
    }

    [Fact]
    public void A_field_an_attribution_explained_away_is_listed_with_the_attribution_and_its_roots()
    {
        var registry = RuleRegistry.CreateCore().RegisterAttribution(new FeeAbsorbedAttribution());
        var map = new SourceMap<string[]>().Text("Id", row => row[0]).Text("Ref", _ => "T1").Text("Gross", row => row[1]).Text("Fee", row => row[2]);
        var result = Reconciler.Run(
            Reconciler.Compile(ProfileDocument.Parse(ExplainedProfile), registry),
            RecordSources.FromObjects("left", [new[] { "L1", "1000", "10" }], map),
            RecordSources.FromObjects("right", [new[] { "R1", "1001", "10.01" }], map),
            ReferenceDataSet.Empty);

        var entry = Matched(result);

        Assert.Equal(FieldOutcome.WithinTolerance, entry.Outcome);
        Assert.Equal(["Gross"], entry.Diffs.Select(diff => diff.Field.Name), StringComparer.Ordinal);
        Assert.Equal("Fee:Explained:NotEmpty:NotEmpty:test.feeAbsorbed[Gross]", Dump(entry));
        Assert.Equal((3, 3), (entry.FieldsCompared, entry.FieldsMeasured));
    }

    [Fact]
    public void An_entry_where_everything_agrees_has_an_empty_shared_list_and_the_counts()
    {
        var result = Run(
            FeeProfile(),
            Columns + "\nL1,T1,1.00\nL2,T2,2.00",
            Columns + "\nR1,T1,1.00\nR2,T2,2.00");

        var entries = result.Entries.Where(entry => entry.Alignment == Alignment.Matched).ToArray();

        Assert.Equal(2, entries.Length);
        Assert.All(entries, entry =>
        {
            Assert.Equal(FieldOutcome.Exact, entry.Outcome);
            Assert.True(entry.Evidence.IsEmpty);
            Assert.Equal((2, 2), (entry.FieldsCompared, entry.FieldsMeasured));
        });
        Assert.Equal(entries[0].Evidence, entries[1].Evidence);
    }

    [Fact]
    public void A_value_on_one_side_only_is_one_break_in_the_diffs_with_its_reason_and_is_not_listed_again()
    {
        var entry = Matched(Run(FeeProfile(), Columns + "\nL1,T1,1.00", Columns + "\nR1,T1,"));

        var diff = Assert.Single(entry.Diffs);
        Assert.Equal(FieldOutcome.Break, diff.Outcome);
        Assert.Equal(EmptyReason.NotEmpty, diff.Left.Reason);
        Assert.Equal(EmptyReason.BlankInSource, diff.Right.Reason);
        Assert.True(entry.Evidence.IsEmpty);
        Assert.Equal((2, 2), (entry.FieldsCompared, entry.FieldsMeasured));
    }

    [Fact]
    public void An_entry_that_is_not_matched_has_no_counts_and_an_empty_list()
    {
        var result = Run(FeeProfile(), Columns + "\nL1,T1,1.00", Columns + "\nR1,T2,1.00");

        Assert.All(result.Entries, entry =>
        {
            Assert.NotEqual(Alignment.Matched, entry.Alignment);
            Assert.Equal((0, 0), (entry.FieldsCompared, entry.FieldsMeasured));
            Assert.True(entry.Evidence.IsEmpty);
        });
    }

    [Fact]
    public void The_new_members_leave_the_existing_output_of_an_entry_as_it_was()
    {
        var blankBoth = Matched(Run(FeeProfile(), Columns + "\nL1,T1,", Columns + "\nR1,T1,"));
        var plain = Matched(Run(FeeProfile(), Columns + "\nL1,T1,1.00", Columns + "\nR1,T1,1.00"));

        Assert.Equal(blankBoth.Outcome, plain.Outcome);
        Assert.Equal(blankBoth.Diffs, plain.Diffs);
        Assert.Equal(blankBoth.Composition, plain.Composition);
        Assert.Empty(blankBoth.Diffs);
    }
}
