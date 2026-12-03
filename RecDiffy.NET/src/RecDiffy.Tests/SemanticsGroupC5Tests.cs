using RecDiffy.Results;
using static RecDiffy.Tests.SemanticsGroupAHarness;
using static RecDiffy.Tests.SemanticsGroupCVerdictHarness;

namespace RecDiffy.Tests;

// C5. Under formatVersion 2 a condition is true, false or unknown, and it is unknown when its subject is blank or unknown.
// An applicableWhen that is unknown compares the field anyway: agreement settles it, and a gap is unresolved. A tolerance
// whose when is unknown is not used. Under formatVersion 1 a condition is true or false, and a blank subject is false.
public class SemanticsGroupC5Tests
{
    private static (ResultEntry V1, ResultEntry V2) Both(Func<int, string> profile, string left, string right) =>
        (Matched(Run(profile(1), left, right)), Matched(Run(profile(2), left, right)));

    private const string Header = "Id,Ref,Kind,Accrued\n";

    // H1. The field applies to bonds. The asset class is blank, so whether it applies is not known.
    private static string AppliesToBonds(int version, string when = "\"applicableWhen\": { \"field\": \"AssetClass\", \"equals\": \"bond\" }") => Document(
        version,
        [KeyField, "{ \"name\": \"AssetClass\", \"type\": \"Symbol\", \"role\": \"Identity\" }", Field("Accrued", "Decimal", "Economic", 2)],
        Side([KeyRule, Symbol("Kind", "AssetClass")], [Number("Accrued", "Accrued")]),
        Side([KeyRule, Symbol("Kind", "AssetClass")], [Number("Accrued", "Accrued")]),
        "Id,Ref,Kind,Accrued",
        PairPath("\"Accrued\": { " + when + " }"));

    [Fact]
    public void H1_a_blank_subject_that_was_skipped_as_false_is_compared_in_version_2_and_unresolved_when_it_differs()
    {
        var (v1, v2) = Both(version => AppliesToBonds(version), Header + "L1,T1,,15.00", Header + "R1,T1,,150.00");

        Assert.Equal(FieldOutcome.Exact, v1.Outcome);
        Assert.Equal("Accrued:SkippedByCondition:NotEmpty:NotEmpty", Evidence(v1));

        Assert.Equal(FieldOutcome.Unresolved, v2.Outcome);
        Assert.Equal("Accrued:Unresolved:ApplicabilityUnknown:NotEmpty:NotEmpty", Diffs(v2));
        Assert.Equal(135.00m, Assert.Single(v2.Diffs).Delta.Number);
    }

    [Fact]
    public void H1_when_the_two_values_agree_the_unknown_condition_does_not_matter()
    {
        var (v1, v2) = Both(version => AppliesToBonds(version), Header + "L1,T1,,15.00", Header + "R1,T1,,15.00");

        Assert.Equal((FieldOutcome.Exact, FieldOutcome.Exact), (v1.Outcome, v2.Outcome));
        Assert.Empty(v2.Diffs);
    }

    [Theory]
    [InlineData("Bond", "Bond", "15.00", "150.00", FieldOutcome.Exact, FieldOutcome.NothingCompared)]
    [InlineData("bond", "bond", "15.00", "150.00", FieldOutcome.Break, FieldOutcome.Break)]
    [InlineData("bond", "", "15.00", "150.00", FieldOutcome.Break, FieldOutcome.Break)]
    public void A_condition_that_is_known_means_the_same_in_both_versions(string leftKind, string rightKind, string leftValue, string rightValue, FieldOutcome version1, FieldOutcome version2)
    {
        var (v1, v2) = Both(version => AppliesToBonds(version), Header + $"L1,T1,{leftKind},{leftValue}", Header + $"R1,T1,{rightKind},{rightValue}");

        Assert.Equal((version1, version2), (v1.Outcome, v2.Outcome));
    }

    // H2. The legs of a package disagree on the asset class, so the asset class is unknown, and so is whether the field applies.
    private static string LegsDisagreeOnClass(int version) => Document(
        version,
        [KeyField, LegField, "{ \"name\": \"AssetClass\", \"type\": \"Symbol\", \"role\": \"Identity\" }", Field("Accrued", "Decimal", "Economic", 2)],
        Side([KeyRule, Symbol("Leg", "Leg"), Symbol("Kind", "AssetClass")], [Number("Accrued", "Accrued")]),
        Side([KeyRule, Symbol("Leg", "Leg"), Symbol("Kind", "AssetClass")], [Number("Accrued", "Accrued")]),
        "Id,Ref,Leg,Kind,Accrued",
        PairPath("\"Accrued\": { \"applicableWhen\": { \"field\": \"AssetClass\", \"equals\": \"bond\" } }"),
        BothSides(PackageOf(", \"aggregate\": { \"Accrued\": \"Sum\" }")));

    [Fact]
    public void H2_legs_that_disagree_on_the_condition_subject_leave_the_condition_unknown()
    {
        const string header = "Id,Ref,Leg,Kind,Accrued\n";
        var (v1, v2) = Both(
            LegsDisagreeOnClass,
            header + "L1,S1,PAY,Bond,10.00\nL2,S1,REC,Swap,5.00",
            header + "R1,S1,PAY,Bond,20.00\nR2,S1,REC,Swap,5.00");

        Assert.Equal(FieldOutcome.Exact, v1.Outcome);
        Assert.Equal(FieldOutcome.Unresolved, v2.Outcome);
        Assert.Contains("Accrued:Unresolved:ApplicabilityUnknown", Diffs(v2), StringComparison.Ordinal);
    }

    // D7. A condition that names something that is neither a field nor a listed column. Version 2 refuses it when the profile is compiled.
    private static string NamesNothing(int version) => Document(
        version,
        [KeyField, Field("Accrued", "Decimal", "Economic", 2)],
        Side([KeyRule], [Number("Accrued", "Accrued")]),
        Side([KeyRule], [Number("Accrued", "Accrued")]),
        "Id,Ref,Accrued",
        PairPath("\"Accrued\": { \"applicableWhen\": { \"field\": \"Typo\", \"equals\": \"bond\" } }"));

    [Fact]
    public void D7_a_condition_on_a_name_the_data_does_not_have_is_exact_in_version_1_and_refused_when_a_version_2_profile_is_compiled()
    {
        var withoutColumns = NamesNothing(1).Replace(", \"columns\": [ \"Id\", \"Ref\", \"Accrued\" ]", "", StringComparison.Ordinal);
        var v1 = Matched(Run(withoutColumns, "Id,Ref,Accrued\nL1,T1,15.00", "Id,Ref,Accrued\nR1,T1,150.00"));

        Assert.Equal(FieldOutcome.Exact, v1.Outcome);
        Assert.Contains(SemanticsGroupCHarness.Refusal(NamesNothing(2)), error => error.Code is "UnknownColumn");
    }

    // A tolerance that is allowed only for one asset class.
    private static string ToleranceOnlyForBonds(int version, string when) => Document(
        version,
        [KeyField, "{ \"name\": \"AssetClass\", \"type\": \"Symbol\", \"role\": \"Identity\" }", Field("Accrued", "Decimal", "Economic", 2)],
        Side([KeyRule, Symbol("Kind", "AssetClass")], [Number("Accrued", "Accrued")]),
        Side([KeyRule, Symbol("Kind", "AssetClass")], [Number("Accrued", "Accrued")]),
        "Id,Ref,Kind,Accrued",
        PairPath("\"Accrued\": { \"tolerance\": { \"absolute\": 1.00, \"when\": " + when + " } }"));

    [Theory]
    [InlineData("{ \"field\": \"AssetClass\", \"equals\": \"Bond\" }", "Bond", FieldOutcome.WithinTolerance, FieldOutcome.WithinTolerance)]
    [InlineData("{ \"field\": \"AssetClass\", \"equals\": \"Bond\" }", "Swap", FieldOutcome.Break, FieldOutcome.Break)]
    [InlineData("{ \"field\": \"AssetClass\", \"equals\": \"Bond\" }", "", FieldOutcome.Break, FieldOutcome.Unresolved)]
    [InlineData("{ \"field\": \"AssetClass\", \"notEquals\": \"Swap\" }", "", FieldOutcome.Break, FieldOutcome.Unresolved)]
    [InlineData("{ \"field\": \"AssetClass\", \"notEquals\": \"Swap\" }", "Bond", FieldOutcome.WithinTolerance, FieldOutcome.WithinTolerance)]
    public void A_tolerance_whose_condition_is_unknown_is_not_used(string when, string kind, FieldOutcome version1, FieldOutcome version2)
    {
        var (v1, v2) = Both(version => ToleranceOnlyForBonds(version, when), Header + $"L1,T1,{kind},10.00", Header + $"R1,T1,{kind},10.50");

        Assert.Equal((version1, version2), (v1.Outcome, v2.Outcome));
        if (version2 is FieldOutcome.Unresolved)
        {
            var diff = Assert.Single(v2.Diffs);
            Assert.Equal((UnresolvedCause.ToleranceUnknown, 0.50m), (diff.Cause, diff.Delta.Number));
        }
    }

    [Fact]
    public void A_clause_that_names_the_empty_text_tests_the_blank_and_a_blank_the_source_states_answers_it()
    {
        var (v1, v2) = Both(
            version => ToleranceOnlyForBonds(version, "{ \"field\": \"AssetClass\", \"equals\": \"\" }"),
            Header + "L1,T1,,10.00",
            Header + "R1,T1,,10.50");

        Assert.Equal((FieldOutcome.WithinTolerance, FieldOutcome.WithinTolerance), (v1.Outcome, v2.Outcome));
    }

    [Fact]
    public void Version_1_never_reads_a_condition_as_unknown()
    {
        var results = new[]
        {
            Run(AppliesToBonds(1), Header + "L1,T1,,15.00", Header + "R1,T1,,150.00"),
            Run(ToleranceOnlyForBonds(1, "{ \"field\": \"AssetClass\", \"equals\": \"Bond\" }"), Header + "L1,T1,,10.00", Header + "R1,T1,,10.50"),
        };

        Assert.All(results, result => Assert.Equal(0, result.Summary.Unresolved()));
    }
}
