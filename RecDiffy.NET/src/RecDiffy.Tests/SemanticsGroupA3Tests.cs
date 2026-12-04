using RecDiffy.Results;
using RecDiffy.RulePacks.Trading;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// A3. A formula has a domain: net cash is priced per 100 for Bond, per unit for Equity, Forward, Swap and Corporate, and it is not
// explained for any other asset class or when the asset class is empty (issue 73).
public class SemanticsGroupA3Tests
{
    private static string QuantityToleranceProfile() => Profile(TradeProfileFields, TradeSide, "\"Quantity\": { \"tolerance\": { \"absolute\": 1 } }, " + NetCashDiff);

    // E4. Upper case BOND is not the value the formula prices per 100, and it is not a per-unit class either.
    [Fact]
    public void An_asset_class_outside_the_formula_domain_is_a_break()
    {
        var result = Run(
            QuantityToleranceProfile(),
            TradeColumns + "\nL1,T1,BUY,BOND,1000000,99.50,0,0,995000.00",
            TradeColumns + "\nR1,T1,BUY,BOND,1000001,99.50,0,0,995099.50");

        Assert.Equal(FieldOutcome.Break, OutcomeOf(result, "NetCash"));
    }

    // The control: Bond is priced per 100, so one more unit of face adds 0.995, which rounds to 1.00 at 2 places.
    [Fact]
    public void Bond_is_priced_per_100_and_still_explains_net_cash()
    {
        var result = Run(
            QuantityToleranceProfile(),
            TradeColumns + "\nL1,T1,BUY,Bond,1000000,99.50,0,0,995000.00",
            TradeColumns + "\nR1,T1,BUY,Bond,1000001,99.50,0,0,995001.00");

        Assert.Equal(FieldOutcome.WithinTolerance, OutcomeOf(result, "NetCash"));
    }

    [Theory]
    [InlineData("Equity")]
    [InlineData("Forward")]
    [InlineData("Swap")]
    [InlineData("Corporate")]
    public void The_per_unit_asset_classes_still_explain_net_cash(string asset)
    {
        var result = Run(
            QuantityToleranceProfile(),
            TradeColumns + $"\nL1,T1,BUY,{asset},100,10.00,0.00,0.00,1000.00",
            TradeColumns + $"\nR1,T1,BUY,{asset},101,10.00,0.00,0.00,1010.00");

        Assert.Equal(FieldOutcome.WithinTolerance, OutcomeOf(result, "NetCash"));
    }

    [Fact]
    public void No_asset_class_on_either_side_is_not_priced_per_unit()
    {
        var result = Run(
            QuantityToleranceProfile(),
            TradeColumns + "\nL1,T1,BUY,,100,10.00,0.00,0.00,1000.00",
            TradeColumns + "\nR1,T1,BUY,,101,10.00,0.00,0.00,1010.00");

        Assert.Equal(FieldOutcome.Break, OutcomeOf(result, "NetCash"));
    }

    [Fact]
    public void The_trading_pack_registers_the_replacement_under_the_same_name()
    {
        var registry = TradingRulePack.AddTo(RuleRegistry.CreateCore());

        Assert.IsType<AcceptedTermsNetCashAttribution>(registry.Attributions.Find("trading.netCash"));
    }
}
