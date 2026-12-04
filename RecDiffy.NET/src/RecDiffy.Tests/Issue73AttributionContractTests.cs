using RecDiffy.Results;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// Issue 73, the attribution input contract. An explanation of a difference is accepted only when every term of its
// arithmetic was accepted by the profile. These tests run whole profiles through the engine, in both format versions, and
// every profile declares a culture. The columns are Id,Ref,Side,Kind,Qty,Px,Accrued,Fee,Net.
public class Issue73AttributionContractTests
{
    private const string Net = "\"NetCash\": { \"tolerance\": { \"attributed\": \"trading.netCash\" } }";
    private const string AccruedForBondsOnly = "\"Accrued\": { \"applicableWhen\": { \"field\": \"AssetClass\", \"equals\": \"Bond\" } }";
    private const string FeesWithinFiveCents = "\"Fees\": { \"tolerance\": { \"absolute\": 0.05 } }";
    private const string PriceWithinOneCent = "\"Price\": { \"tolerance\": { \"absolute\": 0.01 } }";

    private static readonly string[] Columns = ["Id", "Ref", "Side", "Kind", "Qty", "Px", "Accrued", "Fee", "Net"];

    private static string Trade(int version, string diff, string? side = null) =>
        Issue73ReadContractTests.Profile(version, Columns, Issue73ReadContractTests.TradeFields, side ?? TradeSide, diff);

    private static (string Left, string Right) Rows(string left, string right) => ($"{TradeColumns}\n{left}", $"{TradeColumns}\n{right}");

    private static FieldOutcome? Run(int version, string diff, string left, string right, string? side = null)
    {
        var (leftTable, rightTable) = Rows(left, right);
        return OutcomeOf(SemanticsGroupAHarness.Run(Trade(version, diff, side), leftTable, rightTable), "NetCash");
    }

    private static readonly string[] AllRules = [Number("Qty", "Quantity"), Number("Px", "Price"), Number("Accrued", "Accrued"), Number("Fee", "Fees"), Number("Net", "NetCash")];

    private static readonly string[] Identity = [KeyRule, Symbol("Side", "Side"), Symbol("Kind", "AssetClass")];

    // Accrued is written only when the side is BUY, so a SELL trade leaves it declared and never written.
    private static string WithAccruedOnlyForBuys => Side(Identity, [.. AllRules.Select(rule => rule.Contains("\"to\": \"Accrued\"", StringComparison.Ordinal)
        ? Issue73ReadContractTests.Call("decimal.parse", "\"from\": \"Accrued\", \"to\": \"Accrued\"", Issue73ReadContractTests.Equal("Side", "BUY"))
        : rule)]);

    // The same trade profile with the rule that writes one field left out. A field that is compared must be written, so the
    // fields the formula only selects by are the ones left out here.
    private static string WithoutAssetClassRule => Side([.. Identity.Where(rule => !rule.Contains("AssetClass", StringComparison.Ordinal))], AllRules);

    private static string WithoutSideRule => Side([.. Identity.Where(rule => !rule.Contains("\"to\": \"Side\"", StringComparison.Ordinal))], AllRules);

    // The reviewer's row. Accrued 5.00 against 15.00 is left out for an equity. Fees differ by a cent inside five. Net cash
    // differs by 10.01, which the accrued difference and the fee difference together explain.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_difference_in_an_input_the_profile_left_uncompared_is_not_explained_away(int version) =>
        Assert.Equal(
            FieldOutcome.Break,
            Run(version, AccruedForBondsOnly + ", " + FeesWithinFiveCents + ", " + Net, "L1,T1,BUY,Equity,100,10.00,5.00,1.00,1000.00", "R1,T1,BUY,Equity,100,10.00,15.00,1.01,1010.01"));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void An_uncompared_difference_beside_a_price_inside_its_tolerance_keeps_the_measured_outcome(int version) =>
        Assert.Equal(
            FieldOutcome.Break,
            Run(version, AccruedForBondsOnly + ", " + PriceWithinOneCent + ", " + Net, "L1,T1,BUY,Equity,100,10.00,5.00,0.00,1000.00", "R1,T1,BUY,Equity,100,10.01,15.00,0.00,1011.00"));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void An_equity_with_accrued_zero_on_both_sides_is_still_explained_by_a_price_inside_its_tolerance(int version) =>
        Assert.Equal(
            FieldOutcome.WithinTolerance,
            Run(version, AccruedForBondsOnly + ", " + PriceWithinOneCent + ", " + Net, "L1,T1,BUY,Equity,100,10.00,0.00,1.00,1000.00", "R1,T1,BUY,Equity,100,10.01,0.00,1.00,1001.00"));

    [Theory]
    [InlineData(1, true)]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(2, false)]
    public void An_equity_with_accrued_blank_on_both_sides_is_still_explained_by_a_price_inside_its_tolerance(int version, bool exempted) =>
        Assert.Equal(
            FieldOutcome.WithinTolerance,
            Run(version, (exempted ? AccruedForBondsOnly + ", " : "") + PriceWithinOneCent + ", " + Net, "L1,T1,BUY,Equity,100,10.00,,1.00,1000.00", "R1,T1,BUY,Equity,100,10.01,,1.00,1001.00"));

    // A blank the source states adds nothing, as a zero does, so an uncompared accrued of 0.00 against a blank is the same amount.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void An_uncompared_input_that_is_zero_on_one_side_and_blank_on_the_other_is_still_explained_by_a_price_inside_its_tolerance(int version) =>
        Assert.Equal(
            FieldOutcome.WithinTolerance,
            Run(version, AccruedForBondsOnly + ", " + PriceWithinOneCent + ", " + Net, "L1,T1,BUY,Equity,100,10.00,0.00,1.00,1000.00", "R1,T1,BUY,Equity,100,10.01,,1.00,1001.00"));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void An_uncompared_input_that_is_blank_on_one_side_and_an_amount_on_the_other_is_not_explained_away(int version) =>
        Assert.Equal(
            FieldOutcome.Break,
            Run(version, AccruedForBondsOnly + ", " + PriceWithinOneCent + ", " + Net, "L1,T1,BUY,Equity,100,10.00,,1.00,1000.00", "R1,T1,BUY,Equity,100,10.01,15.00,1.00,1016.00"));

    // A compared accrued that is blank on one side and 0.00 on the other is a Break of its own, and net cash keeps it.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_compared_input_that_is_zero_on_one_side_and_blank_on_the_other_is_a_break_and_keeps_net_cash_a_break(int version) =>
        Assert.Equal(
            FieldOutcome.Break,
            Run(version, PriceWithinOneCent + ", " + Net, "L1,T1,BUY,Equity,100,10.00,0.00,1.00,1000.00", "R1,T1,BUY,Equity,100,10.01,,1.00,1001.00"));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_compared_input_inside_its_tolerance_still_explains_the_difference(int version) =>
        Assert.Equal(
            FieldOutcome.WithinTolerance,
            Run(version, FeesWithinFiveCents + ", " + Net, "L1,T1,BUY,Equity,100,10.00,0.00,1.00,1000.00", "R1,T1,BUY,Equity,100,10.00,0.00,1.01,1000.01"));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void An_input_that_is_a_break_keeps_the_break(int version) =>
        Assert.Equal(
            FieldOutcome.Break,
            Run(version, FeesWithinFiveCents + ", " + Net, "L1,T1,BUY,Equity,100,10.00,0.00,1.00,1000.00", "R1,T1,BUY,Equity,100,10.00,0.00,2.00,1001.00"));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void An_asset_class_that_differs_between_the_sides_is_not_taken_from_the_left(int version) =>
        Assert.Equal(
            FieldOutcome.Break,
            Run(version, PriceWithinOneCent + ", " + Net, "L1,T1,BUY,Equity,100,10.00,0.00,0.00,1000.00", "R1,T1,BUY,Bond,100,10.01,0.00,0.00,1001.00"));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_side_that_differs_between_the_sides_is_not_taken_from_the_left(int version) =>
        Assert.Equal(
            FieldOutcome.Break,
            Run(version, FeesWithinFiveCents + ", " + Net, "L1,T1,BUY,Equity,100,10.00,0.00,1.00,1000.00", "R1,T1,SELL,Equity,100,10.00,0.00,1.01,1000.01"));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void An_empty_asset_class_is_not_priced_per_unit(int version) =>
        Assert.Equal(
            FieldOutcome.Break,
            Run(version, PriceWithinOneCent + ", " + Net, "L1,T1,BUY,,100,10.00,0.00,0.00,1000.00", "R1,T1,BUY,,100,10.01,0.00,0.00,1001.00"));

    [Theory]
    [InlineData(1, FieldOutcome.Break)]
    [InlineData(2, FieldOutcome.Unresolved)]
    public void An_input_a_rule_did_not_write_is_unknown_not_zero(int version, FieldOutcome expected) =>
        Assert.Equal(
            expected,
            Run(version, PriceWithinOneCent + ", " + Net, "L1,T1,SELL,Equity,100,10.00,0.00,0.00,1000.00", "R1,T1,SELL,Equity,100,10.01,0.00,0.00,1001.00", WithAccruedOnlyForBuys));

    [Theory]
    [InlineData(1, FieldOutcome.Break)]
    [InlineData(2, FieldOutcome.Unresolved)]
    public void A_selector_no_rule_wrote_is_unknown_not_a_default(int version, FieldOutcome expected) =>
        Assert.Equal(
            expected,
            Run(version, PriceWithinOneCent + ", " + Net, "L1,T1,BUY,Equity,100,10.00,0.00,0.00,1000.00", "R1,T1,BUY,Equity,100,10.01,0.00,0.00,1001.00", WithoutAssetClassRule));

    [Theory]
    [InlineData(1, FieldOutcome.Break)]
    [InlineData(2, FieldOutcome.Unresolved)]
    public void A_side_no_rule_wrote_is_unknown_not_a_default(int version, FieldOutcome expected) =>
        Assert.Equal(
            expected,
            Run(version, PriceWithinOneCent + ", " + Net, "L1,T1,BUY,Equity,100,10.00,0.00,0.00,1000.00", "R1,T1,BUY,Equity,100,10.01,0.00,0.00,1001.00", WithoutSideRule));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void An_explained_field_names_the_inputs_that_moved(int version)
    {
        var (left, right) = Rows("L1,T1,BUY,Equity,100,10.00,0.00,1.00,1000.00", "R1,T1,BUY,Equity,100,10.01,0.00,1.01,1001.01");
        var result = SemanticsGroupAHarness.Run(Trade(version, PriceWithinOneCent + ", " + FeesWithinFiveCents + ", " + Net), left, right);

        var diff = Assert.Single(result.Entries.SelectMany(entry => entry.Diffs), diff => diff.Field.Name == "NetCash");
        Assert.Equal(FieldOutcome.WithinTolerance, diff.Outcome);
        Assert.Equal(["Price", "Fees"], diff.AttributedTo, StringComparer.Ordinal);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_refused_explanation_names_no_inputs(int version)
    {
        var (left, right) = Rows("L1,T1,BUY,Equity,100,10.00,5.00,1.00,1000.00", "R1,T1,BUY,Equity,100,10.00,15.00,1.01,1010.01");
        var result = SemanticsGroupAHarness.Run(Trade(version, AccruedForBondsOnly + ", " + FeesWithinFiveCents + ", " + Net), left, right);

        var diff = Assert.Single(result.Entries.SelectMany(entry => entry.Diffs), diff => diff.Field.Name == "NetCash");
        Assert.Equal(FieldOutcome.Break, diff.Outcome);
        Assert.Empty(diff.AttributedTo);
    }

    // A field the profile does not declare is not part of the reconciliation, and is read as a blank on both sides. The
    // explanation then stands only if the declared terms close the arithmetic by themselves.
    private static string[] FieldsWithout(params string[] names) => [.. Issue73ReadContractTests.TradeFields.Where(field => !names.Any(name => field.Contains("\"" + name + "\"", StringComparison.Ordinal)))];

    private static string SideWithout(params string[] fields) => Side(
        [.. Identity.Where(rule => !fields.Any(name => rule.Contains("\"to\": \"" + name + "\"", StringComparison.Ordinal)))],
        [.. AllRules.Where(rule => !fields.Any(name => rule.Contains("\"to\": \"" + name + "\"", StringComparison.Ordinal)))]);

    private static FieldOutcome? RunWithout(int version, string[] names, string diff, string left, string right)
    {
        var (leftTable, rightTable) = Rows(left, right);
        var profile = Issue73ReadContractTests.Profile(version, Columns, FieldsWithout(names), SideWithout(names), diff);
        return OutcomeOf(SemanticsGroupAHarness.Run(profile, leftTable, rightTable), "NetCash");
    }

    // Format version 1 keeps the release's reading: a fee the profile does not declare is not a compared term, so net cash stays a Break (D15).
    [Theory]
    [InlineData(1, FieldOutcome.Break)]
    [InlineData(2, FieldOutcome.WithinTolerance)]
    public void A_profile_that_declares_no_side_and_no_fees_still_explains_a_price_inside_its_tolerance(int version, FieldOutcome expected) =>
        Assert.Equal(
            expected,
            RunWithout(version, ["Side", "Fees"], PriceWithinOneCent + ", " + Net, "L1,T1,BUY,Equity,100,10.00,0.00,0.00,1000.00", "R1,T1,BUY,Equity,100,10.01,0.00,0.00,1001.00"));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_profile_that_declares_no_fees_does_not_explain_a_difference_only_a_fee_could_make(int version) =>
        Assert.Equal(
            FieldOutcome.Break,
            RunWithout(version, ["Side", "Fees"], PriceWithinOneCent + ", " + Net, "L1,T1,BUY,Equity,100,10.00,0.00,0.00,1000.00", "R1,T1,BUY,Equity,100,10.01,0.00,0.00,1002.00"));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_profile_that_declares_no_asset_class_does_not_price_net_cash_per_unit(int version) =>
        Assert.Equal(
            FieldOutcome.Break,
            RunWithout(version, ["AssetClass"], PriceWithinOneCent + ", " + Net, "L1,T1,BUY,Equity,100,10.00,0.00,0.00,1000.00", "R1,T1,BUY,Equity,100,10.01,0.00,0.00,1001.00"));

    // The experiments of the research, each as the profile that showed it.
    private static readonly string[] QuantityAndFees =
    [
        KeyField,
        Field("Quantity", "Decimal", "Economic", 0),
        Field("Fees", "Decimal", "Economic", 2),
    ];

    private static string E1Profile(int version) => Issue73ReadContractTests.Profile(
        version,
        ["Id", "Ref", "Qty", "Fee"],
        QuantityAndFees,
        Side([KeyRule], [Number("Qty", "Quantity"), Number("Fee", "Fees")]),
        "\"Quantity\": { \"applicableWhen\": " + NeverHolds + " }, \"Fees\": { \"attributed\": \"trading.proRataToQuantity\" }");

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void E1_a_difference_explained_by_a_root_that_was_not_compared_still_breaks(int version)
    {
        var result = SemanticsGroupAHarness.Run(E1Profile(version), "Id,Ref,Qty,Fee\nL1,T1,10,1.00", "Id,Ref,Qty,Fee\nR1,T1,20,2.00");

        Assert.Equal(FieldOutcome.Break, OutcomeOf(result, "Fees"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void E2_net_cash_missing_on_one_side_still_breaks(int version) =>
        Assert.Equal(
            FieldOutcome.Break,
            Run(version, "\"Price\": { \"tolerance\": { \"absolute\": 0.01 } }, " + Net, "L1,T1,BUY,Equity,100,100.000001,0,0,10000.00", "R1,T1,BUY,Equity,100,100.000002,0,0,"));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void E3_a_million_of_net_cash_explained_by_a_quantity_that_was_not_compared_still_breaks(int version) =>
        Assert.Equal(
            FieldOutcome.Break,
            Run(version, "\"Quantity\": { \"applicableWhen\": " + NeverHolds + " }, \"Fees\": { \"tolerance\": { \"absolute\": 0.01 } }, " + Net, "L1,T1,BUY,Equity,10000,100.00,0,10.00,1000010.00", "R1,T1,BUY,Equity,20000,100.00,0,10.01,2000010.01"));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void E4_net_cash_with_the_wrong_formula_for_the_asset_class_still_breaks(int version) =>
        Assert.Equal(
            FieldOutcome.Break,
            Run(version, "\"Quantity\": { \"tolerance\": { \"absolute\": 1 } }, " + Net, "L1,T1,BUY,BOND,1000000,99.50,0,0,995000.00", "R1,T1,BUY,BOND,1000001,99.50,0,0,995099.50"));

    // The control of E4: a bond is priced per 100 and a quantity inside its tolerance explains it.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_bond_priced_per_100_is_still_explained(int version) =>
        Assert.Equal(
            FieldOutcome.WithinTolerance,
            Run(version, "\"Quantity\": { \"tolerance\": { \"absolute\": 1 } }, " + Net, "L1,T1,BUY,Bond,1000000,99.50,0,0,995000.00", "R1,T1,BUY,Bond,1000001,99.50,0,0,995001.00"));

    // Pro rata to quantity reads Quantity and the field it explains. It already takes no value from one side alone and treats
    // no unknown as zero, so the same gate is all it needs.
    [Theory]
    [InlineData(1, FieldOutcome.Break)]
    [InlineData(2, FieldOutcome.Unresolved)]
    public void Pro_rata_to_a_quantity_a_rule_did_not_write_is_not_explained(int version, FieldOutcome expected)
    {
        var profile = Issue73ReadContractTests.Profile(
            version,
            ["Id", "Ref", "Qty", "Fee"],
            QuantityAndFees,
            Side([KeyRule], [Issue73ReadContractTests.Call("decimal.parse", "\"from\": \"Qty\", \"to\": \"Quantity\"", Issue73ReadContractTests.Equal("TradeId", "T9")), Number("Fee", "Fees")]),
            "\"Fees\": { \"attributed\": \"trading.proRataToQuantity\" }");

        var result = SemanticsGroupAHarness.Run(profile, "Id,Ref,Qty,Fee\nL1,T1,10,1.00", "Id,Ref,Qty,Fee\nR1,T1,20,2.00");

        Assert.Equal(expected, OutcomeOf(result, "Fees"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Pro_rata_still_explains_a_field_that_moves_with_quantity(int version)
    {
        var profile = Issue73ReadContractTests.Profile(
            version,
            ["Id", "Ref", "Qty", "Fee"],
            QuantityAndFees,
            Side([KeyRule], [Number("Qty", "Quantity"), Number("Fee", "Fees")]),
            "\"Quantity\": { \"tolerance\": { \"absolute\": 400 } }, \"Fees\": { \"attributed\": \"trading.proRataToQuantity\" }");

        var result = SemanticsGroupAHarness.Run(profile, "Id,Ref,Qty,Fee\nL1,T1,1000,50.00", "Id,Ref,Qty,Fee\nR1,T1,800,40.00");

        Assert.Equal(FieldOutcome.WithinTolerance, OutcomeOf(result, "Fees"));
        Assert.Equal(FieldOutcome.WithinTolerance, OutcomeOf(result, "Quantity"));
    }
}
