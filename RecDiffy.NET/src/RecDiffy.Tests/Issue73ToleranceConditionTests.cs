using RecDiffy.Results;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// Issue 73, typed conditions, for a tolerance's condition. A tolerance is granted only when its condition is established on both
// sides. A side whose subject is unknown leaves the tolerance unresolved, and a side that fails the condition refuses it. Every
// profile declares a culture, and every table is the text of a file.
public class Issue73ToleranceConditionTests
{
    private const string Header = "Id,Ref,Qty,Amt,Kind,Desk,AssetClass,TradeDate";

    private static string Row(string id, string quantity, string amount) => $"{id},T1,{quantity},{amount},Bond,A,Bond,2026-01-05";

    private static string Profile(string operand) =>
        Issue73ReadContractTests.Profile(
            2,
            Issue73TypedConditionTests.Columns,
            Issue73TypedConditionTests.Fields,
            Issue73TypedConditionTests.TradeSide(),
            "\"Amount\": { \"tolerance\": { \"absolute\": 0.05, \"when\": " + Issue73TypedConditionTests.When("Quantity", operand) + " } }");

    // The outcome of Amount, which is the field the tolerance is on. Quantity, its subject, may itself be a break.
    private static FieldOutcome Outcome(string leftQuantity, string rightQuantity) =>
        Assert.Single(
            Assert.Single(Run(Profile("\"equals\": 100"), Header + "\n" + Row("L1", leftQuantity, "10.00"), Header + "\n" + Row("R1", rightQuantity, "10.04")).Entries).Diffs,
            diff => string.Equals(diff.Field.Name, "Amount", StringComparison.Ordinal)).Outcome;

    [Fact]
    public void A_tolerance_whose_condition_holds_on_both_sides_is_granted() =>
        Assert.Equal(FieldOutcome.WithinTolerance, Outcome("100", "100.00"));

    [Fact]
    public void A_tolerance_whose_condition_fails_on_one_side_is_refused() =>
        Assert.Equal(FieldOutcome.Break, Outcome("100", "99"));

    [Fact]
    public void A_tolerance_whose_condition_is_unknown_on_one_side_is_not_granted() =>
        Assert.Equal(FieldOutcome.Unresolved, Outcome("100", ""));

    [Fact]
    public void A_tolerance_whose_condition_is_unknown_on_both_sides_is_not_granted() =>
        Assert.Equal(FieldOutcome.Unresolved, Outcome("", ""));

    [Fact]
    public void A_condition_that_fails_on_one_side_wins_over_one_that_is_unknown_on_the_other() =>
        Assert.Equal(FieldOutcome.Break, Outcome("99", ""));
}
