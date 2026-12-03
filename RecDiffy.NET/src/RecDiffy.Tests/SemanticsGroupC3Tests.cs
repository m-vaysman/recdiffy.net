using RecDiffy.Results;
using static RecDiffy.Tests.SemanticsGroupAHarness;
using static RecDiffy.Tests.SemanticsGroupCVerdictHarness;

namespace RecDiffy.Tests;

// C3. Unknown is not equal to unknown, under formatVersion 2. Two blanks the sources state agree. A value against a blank the
// source states is a break. Any other empty value, on either side, leaves the field unknown, and an unknown field is never an
// agreement. Each test runs one profile text under formatVersion 1, which keeps today's result, and under formatVersion 2.
public class SemanticsGroupC3Tests
{
    private static (ResultEntry V1, ResultEntry V2) Both(Func<int, string> profile, string left, string right) =>
        (Matched(Run(profile(1), left, right)), Matched(Run(profile(2), left, right)));

    // A1. A compared field that no rule fills.
    private static string NothingFillsNotional(int version) => Document(
        version,
        [KeyField, Field("Notional", "Decimal", "Economic", 2)],
        Side([KeyRule], []),
        Side([KeyRule], []),
        "Id,Ref,Notional",
        PairPath());

    [Fact]
    public void A1_a_field_nothing_fills_is_exact_in_version_1_and_refused_when_a_version_2_profile_is_compiled()
    {
        var v1 = Matched(Run(NothingFillsNotional(1), "Id,Ref,Notional\nL1,T1,100.00", "Id,Ref,Notional\nR1,T1,250.00"));

        Assert.Equal(FieldOutcome.Exact, v1.Outcome);
        Assert.Empty(v1.Diffs);
        Assert.Equal("Notional:UnknownOnBoth:NeverWritten:NeverWritten", Evidence(v1));

        var refusal = Assert.Single(SemanticsGroupCHarness.Refusal(NothingFillsNotional(2)));
        Assert.Equal("FieldNotProduced", refusal.Code);
    }

    // A2, the control. Both sources state a blank, so the two blanks agree and are counted apart.
    private static string OptionalAccrued(int version) => Document(
        version,
        [KeyField, Field("Quantity", "Decimal", "Economic", 0), Field("Accrued", "Decimal", "Economic", 2)],
        Side([KeyRule], [Number("Qty", "Quantity"), Number("Accrued", "Accrued")]),
        Side([KeyRule], [Number("Qty", "Quantity"), Number("Accrued", "Accrued")]),
        "Id,Ref,Qty,Accrued",
        PairPath());

    [Fact]
    public void A2_a_blank_the_sources_state_on_both_sides_agrees_in_both_versions()
    {
        var (v1, v2) = Both(OptionalAccrued, "Id,Ref,Qty,Accrued\nL1,T1,100,", "Id,Ref,Qty,Accrued\nR1,T1,100,");

        Assert.All([v1, v2], entry =>
        {
            Assert.Equal(FieldOutcome.Exact, entry.Outcome);
            Assert.Empty(entry.Diffs);
            Assert.Equal("Accrued:BlankOnBoth:BlankInSource:BlankInSource", Evidence(entry));
        });
    }

    // K1, the control. A value against a blank the source states is a break, zero included.
    [Fact]
    public void K1_zero_against_a_stated_blank_is_a_break_in_both_versions()
    {
        var (v1, v2) = Both(OptionalAccrued, "Id,Ref,Qty,Accrued\nL1,T1,100,0.00", "Id,Ref,Qty,Accrued\nR1,T1,100,");

        Assert.All([v1, v2], entry =>
        {
            Assert.Equal(FieldOutcome.Break, entry.Outcome);
            Assert.Equal("Accrued:Break:None:NotEmpty:BlankInSource", Diffs(entry));
            Assert.Equal(DeltaKind.None, Assert.Single(entry.Diffs).Delta.Kind);
        });
    }

    // A3. Package legs disagree on a field that declares no way to combine them.
    private static string LegsDisagree(int version) => Document(
        version,
        [KeyField, LegField, Field("Notional", "Decimal", "Economic", 2)],
        Side([KeyRule, Symbol("Leg", "Leg")], [Number("Notional", "Notional")]),
        Side([KeyRule, Symbol("Leg", "Leg")], [Number("Notional", "Notional")]),
        "Id,Ref,Leg,Notional",
        PairPath(),
        BothSides(PackageOf()));

    private const string LegHeader = "Id,Ref,Leg,Notional\n";

    [Fact]
    public void A3_two_totals_unknown_because_the_legs_disagree_are_exact_in_version_1_and_unknown_in_version_2()
    {
        var (v1, v2) = Both(LegsDisagree, LegHeader + "L1,S1,PAY,100.00\nL2,S1,REC,200.00", LegHeader + "R1,S1,PAY,300.00\nR2,S1,REC,450.00");

        Assert.Equal(FieldOutcome.Exact, v1.Outcome);
        Assert.Equal("Notional:UnknownOnBoth:MembersDisagree:MembersDisagree", Evidence(v1));

        Assert.Equal(FieldOutcome.Unresolved, v2.Outcome);
        Assert.Equal("Notional:Unresolved:EmptyValue:MembersDisagree:MembersDisagree", Diffs(v2));
    }

    [Fact]
    public void A_value_against_a_total_that_is_unknown_is_a_break_in_version_1_and_unknown_in_version_2()
    {
        string Profile(int version) => Document(
            version,
            [KeyField, LegField, Field("Notional", "Decimal", "Economic", 2)],
            Side([KeyRule, Symbol("Leg", "Leg")], [Number("Notional", "Notional")]),
            Side([KeyRule, Symbol("Leg", "Leg")], [Number("Notional", "Notional")]),
            "Id,Ref,Leg,Notional",
            PairPath(),
            LeftOnly(PackageOf()));

        var (v1, v2) = Both(Profile, LegHeader + "L1,S1,PAY,100.00\nL2,S1,REC,200.00", LegHeader + "R1,S1,PAY,300.00");

        Assert.Equal(FieldOutcome.Break, v1.Outcome);
        Assert.Equal("Notional:Break:None:MembersDisagree:NotEmpty", Diffs(v1));

        Assert.Equal(FieldOutcome.Unresolved, v2.Outcome);
        Assert.Equal("Notional:Unresolved:EmptyValue:MembersDisagree:NotEmpty", Diffs(v2));
    }

    // A5. Two totals past the decimal range.
    private static string TotalsOverflow(int version) => Document(
        version,
        [KeyField, LegField, Field("Notional", "Decimal", "Economic", 0)],
        Side([KeyRule, Symbol("Leg", "Leg")], [Number("Notional", "Notional")]),
        Side([KeyRule, Symbol("Leg", "Leg")], [Number("Notional", "Notional")]),
        "Id,Ref,Leg,Notional",
        PairPath(),
        BothSides(PackageOf(", \"aggregate\": { \"Notional\": \"Sum\" }")));

    [Fact]
    public void A5_two_totals_past_the_decimal_range_are_exact_in_version_1_and_unknown_in_version_2()
    {
        const string max = "79228162514264337593543950335";
        var (v1, v2) = Both(TotalsOverflow, LegHeader + $"L1,S1,PAY,{max}\nL2,S1,REC,{max}", LegHeader + $"R1,S1,PAY,{max}\nR2,S1,REC,1");

        Assert.Equal(FieldOutcome.Exact, v1.Outcome);
        Assert.Equal("Notional:UnknownOnBoth:Overflow:Overflow", Evidence(v1));

        Assert.Equal(FieldOutcome.Unresolved, v2.Outcome);
        Assert.Equal("Notional:Unresolved:EmptyValue:Overflow:Overflow", Diffs(v2));
    }

    // A3b. A summed field with one blank member, against a blank. Fees declares "sum", so under version 2 a blank member makes the sum unknown.
    private static string BlankMemberInSum(int version) => Document(
        version,
        [InstrumentField, Field("Quantity", "Decimal", "Economic", 0), Field("Fees", "Decimal", "Economic", 2)],
        Side([InstrumentRule], [Number("Qty", "Quantity"), Number("Fee", "Fees")]),
        Side([InstrumentRule], [Number("Qty", "Quantity"), Number("Fee", "Fees")]),
        "Id,Sym,Qty,Fee",
        GroupPath("[ \"Instrument\" ]", "[ \"Quantity\" ]", "\"Fees\": { \"combine\": \"sum\" }"));

    [Fact]
    public void A3b_a_declared_sum_with_a_blank_member_against_a_blank_is_exact_in_version_1_and_unresolved_in_version_2()
    {
        var (v1, v2) = Both(BlankMemberInSum, "Id,Sym,Qty,Fee\nL1,ABC,40,5.00\nL2,ABC,60,", "Id,Sym,Qty,Fee\nR1,ABC,100,");

        Assert.Equal(FieldOutcome.Exact, v1.Outcome);
        Assert.Equal("Fees:UnknownOnBoth:IncompleteSum:BlankInSource", Evidence(v1));

        Assert.Equal(FieldOutcome.Unresolved, v2.Outcome);
        Assert.Equal("Fees:Unresolved:EmptyValue:IncompleteSum:BlankInSource", Diffs(v2));
    }

    // F1. A rewrite that erases both values.
    private static string RewriteErasesMemo(int version) => Document(
        version,
        [KeyField, "{ \"name\": \"Memo\", \"type\": \"Text\", \"role\": \"Economic\" }"],
        Side([KeyRule, "{ \"rule\": \"text.regex\", \"from\": \"Memo\", \"to\": \"Memo\", \"pattern\": \"^[A-Z]+\", \"replacement\": \"\" }"], []),
        Side([KeyRule, "{ \"rule\": \"text.regex\", \"from\": \"Memo\", \"to\": \"Memo\", \"pattern\": \"^[A-Z]+\", \"replacement\": \"\" }"], []),
        "Id,Ref,Memo",
        PairPath());

    [Fact]
    public void F1_two_values_a_rewrite_erased_are_exact_in_version_1_and_unknown_in_version_2()
    {
        var (v1, v2) = Both(RewriteErasesMemo, "Id,Ref,Memo\nL1,T1,ABC", "Id,Ref,Memo\nR1,T1,XYZ");

        Assert.Equal(FieldOutcome.Exact, v1.Outcome);
        var memo = Assert.Single(v1.Evidence);
        Assert.Equal(EvidenceState.UnknownOnBoth, memo.State);

        Assert.Equal(FieldOutcome.Unresolved, v2.Outcome);
        var diff = Assert.Single(v2.Diffs);
        Assert.Equal((FieldOutcome.Unresolved, UnresolvedCause.EmptyValue), (diff.Outcome, diff.Cause));
        Assert.NotEqual(EmptyReason.BlankInSource, diff.Left.Reason);
        Assert.Equal((memo.Left, memo.Right), (diff.Left.Reason, diff.Right.Reason));
    }

    // T3. Text that members disagree on has no common value. Whichever member is taken, a side whose members share nothing
    // with the other side's values differs from it, so that is a break. Members that share a value with the other side leave it open.
    private static string FillsWithReferences(int version) => Document(
        version,
        [InstrumentField, Field("Quantity", "Decimal", "Economic", 0), "{ \"name\": \"Ref\", \"type\": \"Symbol\", \"role\": \"Economic\" }"],
        Side([InstrumentRule, Symbol("Ref", "Ref")], [Number("Qty", "Quantity")]),
        Side([InstrumentRule, Symbol("Ref", "Ref")], [Number("Qty", "Quantity")]),
        "Id,Sym,Qty,Ref",
        GroupPath("[ \"Instrument\" ]", "[ \"Quantity\" ]", "\"Ref\": { \"combine\": \"same\" }"));

    private const string FillHeader = "Id,Sym,Qty,Ref\n";

    [Theory]
    [InlineData("L1,ABC,60,C3a\nL2,ABC,40,C3b", "R1,ABC,100,T3", FieldOutcome.Break, FieldOutcome.Break)]
    [InlineData("L1,ABC,60,C3a\nL2,ABC,40,C3b", "R1,ABC,100,C3a", FieldOutcome.Break, FieldOutcome.Unresolved)]
    public void Text_members_that_disagree_differ_from_a_side_they_share_no_value_with(string left, string right, FieldOutcome version1, FieldOutcome version2)
    {
        var (v1, v2) = Both(FillsWithReferences, FillHeader + left, FillHeader + right);

        Assert.Equal(version1, v1.Outcome);
        Assert.Equal(version2, v2.Outcome);
    }

    [Fact]
    public void Version_1_never_produces_an_unresolved_field_or_entry()
    {
        var runs = new[]
        {
            Run(NothingFillsNotional(1), "Id,Ref,Notional\nL1,T1,100.00", "Id,Ref,Notional\nR1,T1,250.00"),
            Run(LegsDisagree(1), LegHeader + "L1,S1,PAY,100.00\nL2,S1,REC,200.00", LegHeader + "R1,S1,PAY,300.00\nR2,S1,REC,450.00"),
            Run(BlankMemberInSum(1), "Id,Sym,Qty,Fee\nL1,ABC,40,5.00\nL2,ABC,60,", "Id,Sym,Qty,Fee\nR1,ABC,100,"),
            Run(RewriteErasesMemo(1), "Id,Ref,Memo\nL1,T1,ABC", "Id,Ref,Memo\nR1,T1,XYZ"),
        };

        Assert.All(runs.SelectMany(run => run.Entries), entry =>
        {
            Assert.NotEqual(FieldOutcome.Unresolved, entry.Outcome);
            Assert.DoesNotContain(entry.Diffs, diff => diff.Outcome is FieldOutcome.Unresolved || diff.Cause is not UnresolvedCause.None);
        });
    }
}
