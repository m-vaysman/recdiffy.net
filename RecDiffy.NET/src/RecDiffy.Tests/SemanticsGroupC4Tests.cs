using RecDiffy.Results;
using static RecDiffy.Tests.SemanticsGroupAHarness;
using static RecDiffy.Tests.SemanticsGroupCVerdictHarness;

namespace RecDiffy.Tests;

// C4. Under formatVersion 2 an entry's outcome is computed from its fields: any break is a Break; else any unknown field
// makes it Unresolved; else when no comparison was owed and made it is NothingCompared; else WithinTolerance when any field
// is, else Exact. Under formatVersion 1 the outcome is what it always was, and the two new values never occur.
public class SemanticsGroupC4Tests
{
    private static (ResultEntry V1, ResultEntry V2) Both(Func<int, string> profile, string left, string right) =>
        (Matched(Run(profile(1), left, right)), Matched(Run(profile(2), left, right)));

    [Fact]
    public void The_new_outcomes_are_appended_so_no_existing_value_moves()
    {
        Assert.Equal(
            [("NotCompared", 0), ("Exact", 1), ("WithinTolerance", 2), ("Break", 3), ("Unresolved", 4), ("NothingCompared", 5)],
            Enum.GetValues<FieldOutcome>().Select(value => (value.ToString(), (int)value)).OrderBy(pair => pair.Item2));
        Assert.Equal(
            [("BlankOnBoth", 0), ("UnknownOnBoth", 1), ("SkippedByCondition", 2), ("Explained", 3)],
            Enum.GetValues<EvidenceState>().Where(state => (int)state < 4).Select(state => (state.ToString(), (int)state)).OrderBy(pair => pair.Item2));
    }

    // A4. A condition that holds for no row leaves the field uncompared on every pair.
    private static string ConditionNeverHolds(int version) => Document(
        version,
        [KeyField, "{ \"name\": \"AssetClass\", \"type\": \"Symbol\", \"role\": \"Identity\" }", Field("Accrued", "Decimal", "Economic", 2)],
        Side([KeyRule, Symbol("Kind", "AssetClass")], [Number("Accrued", "Accrued")]),
        Side([KeyRule, Symbol("Kind", "AssetClass")], [Number("Accrued", "Accrued")]),
        "Id,Ref,Kind,Accrued",
        PairPath("\"Accrued\": { \"applicableWhen\": { \"field\": \"AssetClass\", \"equals\": \"bond\" } }"));

    [Fact]
    public void A4_a_condition_that_holds_for_no_row_is_exact_in_version_1_and_nothing_compared_in_version_2()
    {
        var left = "Id,Ref,Kind,Accrued\nL1,T1,Bond,10.00";
        var right = "Id,Ref,Kind,Accrued\nR1,T1,Bond,99.00";
        var v1 = Run(ConditionNeverHolds(1), left, right);
        var v2 = Run(ConditionNeverHolds(2), left, right);

        Assert.Equal(FieldOutcome.Exact, Matched(v1).Outcome);
        Assert.Equal(FieldOutcome.NothingCompared, Matched(v2).Outcome);
        Assert.Equal("Accrued:SkippedByCondition:NotEmpty:NotEmpty", Evidence(Matched(v2)));
        Assert.Equal((2, 1), (Matched(v2).FieldsCompared, Matched(v2).FieldsMeasured));
        Assert.Equal((1, 0, 0, 0), (v1.Summary.Exact, v1.Summary.Unresolved(), v1.Summary.NothingCompared(), v1.Summary.Break));
        Assert.Equal((0, 0, 1, 0), (v2.Summary.Exact, v2.Summary.Unresolved(), v2.Summary.NothingCompared(), v2.Summary.Break));
    }

    [Fact]
    public void The_fields_the_committing_pass_matched_on_are_not_a_comparison_but_a_conserved_field_is()
    {
        string Group(int version) => Document(
            version,
            [InstrumentField, Field("Quantity", "Decimal", "Economic", 0)],
            Side([InstrumentRule], [Number("Qty", "Quantity")]),
            Side([InstrumentRule], [Number("Qty", "Quantity")]),
            "Id,Sym,Qty",
            GroupPath("[ \"Instrument\" ]", "[ \"Quantity\" ]"));

        var (v1, v2) = Both(Group, "Id,Sym,Qty\nL1,ABC,40\nL2,ABC,60", "Id,Sym,Qty\nR1,ABC,100");

        Assert.Equal((FieldOutcome.Exact, FieldOutcome.Exact), (v1.Outcome, v2.Outcome));
        Assert.Equal((2, 2), (v2.FieldsCompared, v2.FieldsMeasured));
    }

    // The precedence of the verdict. Notional is compared and a rule erases it, so it is unknown on every entry.
    private const string ErasedNotional = "{ \"rule\": \"text.regex\", \"from\": \"Notional\", \"to\": \"Notional\", \"pattern\": \"^[A-Z]+\", \"replacement\": \"\" }";

    private static string UnknownBesideKnown(int version, bool withNotional) => Document(
        version,
        [KeyField, Field("Quantity", "Decimal", "Economic", 0), Field("Price", "Decimal", "Economic", 4), .. withNotional ? new[] { "{ \"name\": \"Notional\", \"type\": \"Text\", \"role\": \"Economic\" }" } : []],
        Side([KeyRule, .. withNotional ? new[] { ErasedNotional } : []], [Number("Qty", "Quantity"), Number("Px", "Price")]),
        Side([KeyRule, .. withNotional ? new[] { ErasedNotional } : []], [Number("Qty", "Quantity"), Number("Px", "Price")]),
        "Id,Ref,Qty,Px,Notional",
        PairPath("\"Price\": { \"tolerance\": { \"absolute\": 0.01 } }"));

    private const string Header = "Id,Ref,Qty,Px,Notional\n";

    [Theory]
    [InlineData("100,10.0000,ABC", "101,10.0000,ABC", FieldOutcome.Break, FieldOutcome.Break, FieldOutcome.Break, FieldOutcome.Break)]
    [InlineData("100,10.0000,ABC", "100,10.0050,ABC", FieldOutcome.WithinTolerance, FieldOutcome.Unresolved, FieldOutcome.WithinTolerance, FieldOutcome.WithinTolerance)]
    [InlineData("100,10.0000,ABC", "100,10.0000,ABC", FieldOutcome.Exact, FieldOutcome.Unresolved, FieldOutcome.Exact, FieldOutcome.Exact)]
    public void A_break_outranks_an_unknown_and_an_unknown_outranks_a_tolerance_and_an_agreement(
        string left,
        string right,
        FieldOutcome version1WithUnknown,
        FieldOutcome version2WithUnknown,
        FieldOutcome version1Without,
        FieldOutcome version2Without)
    {
        var withUnknown = Both(version => UnknownBesideKnown(version, true), Header + "L1,T1," + left, Header + "R1,T1," + right);
        var without = Both(version => UnknownBesideKnown(version, false), Header + "L1,T1," + left, Header + "R1,T1," + right);

        Assert.Equal((version1WithUnknown, version2WithUnknown), (withUnknown.V1.Outcome, withUnknown.V2.Outcome));
        Assert.Equal((version1Without, version2Without), (without.V1.Outcome, without.V2.Outcome));
    }

    [Fact]
    public void The_summary_counts_the_new_outcomes_and_the_categories_add_up_to_the_matched_entries()
    {
        var left = Header + "L1,T1,100,10.0000,ABC\nL2,T2,200,20.0000,ABC\nL3,T3,300,30.0000,ABC";
        var right = Header + "R1,T1,101,10.0000,ABC\nR2,T2,200,20.0000,ABC\nR3,T3,300,30.0000,ABC";
        var v1 = Run(UnknownBesideKnown(1, true), left, right).Summary;
        var v2 = Run(UnknownBesideKnown(2, true), left, right).Summary;

        Assert.Equal((3, 0, 2, 1), (v1.Matched, v1.Unresolved(), v1.Exact, v1.Break));
        Assert.Equal((3, 2, 0, 1), (v2.Matched, v2.Unresolved(), v2.Exact, v2.Break));
        Assert.Equal(v2.Matched, v2.Exact + v2.WithinTolerance + v2.Break + v2.Unresolved() + v2.NothingCompared());
        Assert.NotEqual(v1, v2);
    }

    [Fact]
    public void The_coverage_counts_an_unknown_field_apart_and_its_categories_still_add_up()
    {
        var left = Header + "L1,T1,100,10.0000,ABC\nL2,T2,200,20.0000,ABC";
        var right = Header + "R1,T1,100,10.0000,ABC\nR2,T2,201,20.0000,ABC";
        var v1 = Run(UnknownBesideKnown(1, true), left, right).Summary.Coverage();
        var v2 = Run(UnknownBesideKnown(2, true), left, right).Summary.Coverage();

        var notional1 = Assert.Single(v1, row => row.Field == "Notional");
        var notional2 = Assert.Single(v2, row => row.Field == "Notional");
        Assert.Equal((2, 0, 2), (notional1.Pairs, notional1.Unresolved, notional1.UnknownOnBoth));
        Assert.Equal((2, 2, 0), (notional2.Pairs, notional2.Unresolved, notional2.UnknownOnBoth));
        Assert.All(v1.Concat(v2), row =>
            Assert.Equal(
                row.Pairs,
                row.PlainAgreements + row.BlankOnBoth + row.UnknownOnBoth + row.SkippedByCondition + row.Explained + row.WithinTolerance + row.Breaks + row.Unresolved));
        Assert.All(v1, row => Assert.Equal(0, row.Unresolved));
    }

    [Fact]
    public void An_unknown_field_in_the_differences_has_no_delta_and_carries_each_sides_reason()
    {
        var entry = Matched(Run(UnknownBesideKnown(2, true), Header + "L1,T1,100,10.0000,ABC", Header + "R1,T1,100,10.0000,ABC"));

        var diff = Assert.Single(entry.Diffs);
        Assert.Equal(("Notional", FieldOutcome.Unresolved, UnresolvedCause.EmptyValue), (diff.Field.Name, diff.Outcome, diff.Cause));
        Assert.Equal(DeltaKind.None, diff.Delta.Kind);
        Assert.True(diff.Left.IsNull && diff.Right.IsNull);
        Assert.Equal((EmptyReason.Unreadable, EmptyReason.Unreadable), (diff.Left.Reason, diff.Right.Reason));
    }

    [Fact]
    public void Version_1_never_produces_the_two_new_outcomes()
    {
        var results = new[]
        {
            Run(ConditionNeverHolds(1), "Id,Ref,Kind,Accrued\nL1,T1,Bond,10.00", "Id,Ref,Kind,Accrued\nR1,T1,Bond,99.00"),
            Run(UnknownBesideKnown(1, true), Header + "L1,T1,100,10.0000,ABC", Header + "R1,T1,100,10.0000,ABC"),
            Run(UnknownBesideKnown(1, true), Header + "L1,T1,100,10.0000,ABC", Header + "R1,T9,100,10.0000,ABC"),
        };

        Assert.All(results, result =>
        {
            Assert.All(result.Entries, entry => Assert.DoesNotContain(entry.Outcome, new[] { FieldOutcome.Unresolved, FieldOutcome.NothingCompared }));
            Assert.Equal((0, 0), (result.Summary.Unresolved(), result.Summary.NothingCompared()));
        });
    }
}
