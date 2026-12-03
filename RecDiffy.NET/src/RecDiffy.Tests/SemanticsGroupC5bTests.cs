using RecDiffy.Results;
using static RecDiffy.Tests.SemanticsGroupAHarness;
using static RecDiffy.Tests.SemanticsGroupCVerdictHarness;

namespace RecDiffy.Tests;

// C5b. A rule's when is true, false or unknown. Under formatVersion 2 an unknown when, because its subject is blank or unknown,
// means the engine cannot know whether the rule's value belongs on the row: the rule does not run and writes an unknown
// (EmptyReason.ConditionUnknown) into each field it writes. Model 4.6: "The rule writes Unknown(Unfilled)". Under
// formatVersion 1 a blank subject is a false condition: the rule does not run and the field is never written.
public class SemanticsGroupC5bTests
{
    private static (ResultEntry V1, ResultEntry V2) Both(Func<int, string> profile, string left, string right) =>
        (Matched(Run(profile(1), left, right)), Matched(Run(profile(2), left, right)));

    private const string Header = "Id,Ref,Kind,Accrued\n";

    private const string BondsOnly = "{ \"rule\": \"decimal.parse\", \"from\": \"Accrued\", \"to\": \"Accrued\", \"when\": { \"field\": \"Kind\", \"equals\": \"bond\" } }";

    private static string Conditional(int version) => Document(
        version,
        [KeyField, Field("Accrued", "Decimal", "Economic", 2)],
        Side([KeyRule], [BondsOnly]),
        Side([KeyRule], [BondsOnly]),
        "Id,Ref,Kind,Accrued",
        PairPath());

    [Fact]
    public void A_rule_whose_condition_holds_runs_in_both_versions()
    {
        var (v1, v2) = Both(Conditional, Header + "L1,T1,bond,15.00", Header + "R1,T1,bond,15.00");

        Assert.Equal((FieldOutcome.Exact, FieldOutcome.Exact), (v1.Outcome, v2.Outcome));
        Assert.Empty(v2.Evidence);
    }

    [Fact]
    public void A_rule_whose_condition_is_false_leaves_its_field_never_written_in_both_versions()
    {
        var (v1, v2) = Both(Conditional, Header + "L1,T1,swap,15.00", Header + "R1,T1,swap,150.00");

        Assert.Equal("Accrued:UnknownOnBoth:NeverWritten:NeverWritten", Evidence(v1));
        Assert.Equal("Accrued:Unresolved:EmptyValue:NeverWritten:NeverWritten", Diffs(v2));
    }

    [Fact]
    public void A_rule_whose_condition_is_unknown_leaves_its_field_unknown_in_version_2_only()
    {
        var (v1, v2) = Both(Conditional, Header + "L1,T1,,15.00", Header + "R1,T1,,15.00");

        Assert.Equal(FieldOutcome.Exact, v1.Outcome);
        Assert.Equal("Accrued:UnknownOnBoth:NeverWritten:NeverWritten", Evidence(v1));
        Assert.Equal(FieldOutcome.Unresolved, v2.Outcome);
        Assert.Equal("Accrued:Unresolved:EmptyValue:ConditionUnknown:ConditionUnknown", Diffs(v2));
    }

    [Fact]
    public void A_rule_whose_condition_is_unknown_on_one_side_only_leaves_that_side_unknown()
    {
        var (_, v2) = Both(Conditional, Header + "L1,T1,,15.00", Header + "R1,T1,bond,15.00");

        Assert.Equal(FieldOutcome.Unresolved, v2.Outcome);
        Assert.Equal("Accrued:Unresolved:EmptyValue:ConditionUnknown:NotEmpty", Diffs(v2));
    }

    [Fact]
    public void A_second_writer_of_the_field_is_refused_in_version_2_so_a_value_written_earlier_cannot_arise()
    {
        string TwoWriters(int version) => Document(
            version,
            [KeyField, Field("Accrued", "Decimal", "Economic", 2)],
            Side([KeyRule], [Number("Accrued", "Accrued"), BondsOnly]),
            Side([KeyRule], [Number("Accrued", "Accrued"), BondsOnly]),
            "Id,Ref,Kind,Accrued",
            PairPath());

        Assert.Contains(SemanticsGroupCHarness.Refusal(TwoWriters(2)), error => error.Code is "AmbiguousWrite");
    }
}
