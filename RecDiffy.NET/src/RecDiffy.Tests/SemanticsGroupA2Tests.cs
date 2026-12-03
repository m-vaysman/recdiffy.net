using RecDiffy.Results;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// A2. A net cash that is missing on a side is not explained by the attribution.
public class SemanticsGroupA2Tests
{
    private static string PriceToleranceProfile() => Profile(TradeProfileFields, TradeSide, "\"Price\": { \"tolerance\": { \"absolute\": 0.01 } }, " + NetCashDiff);

    // E2. Net cash 10,000.00 on the left against blank on the right, with prices differing by 0.000001 inside tolerance.
    [Fact]
    public void A_net_cash_against_a_blank_is_a_break()
    {
        var result = Run(
            PriceToleranceProfile(),
            TradeColumns + "\nL1,T1,BUY,Equity,100,100.000001,0,0,10000.00",
            TradeColumns + "\nR1,T1,BUY,Equity,100,100.000002,0,0,");

        Assert.Equal(FieldOutcome.Break, OutcomeOf(result, "NetCash"));
    }

    [Fact]
    public void A_net_cash_blank_on_both_sides_is_not_explained_by_the_attribution()
    {
        var result = Run(
            PriceToleranceProfile(),
            TradeColumns + "\nL1,T1,BUY,Equity,100,100.000001,0,0,",
            TradeColumns + "\nR1,T1,BUY,Equity,100,100.000002,0,0,");

        Assert.NotEqual(FieldOutcome.WithinTolerance, OutcomeOf(result, "NetCash"));
    }

    [Fact]
    public void A_net_cash_present_on_both_sides_with_a_price_move_is_still_explained()
    {
        var result = Run(
            PriceToleranceProfile(),
            TradeColumns + "\nL1,T1,BUY,Equity,100,10.00,0,0,1000.00",
            TradeColumns + "\nR1,T1,BUY,Equity,100,10.01,0,0,1001.00");

        Assert.Equal(FieldOutcome.WithinTolerance, OutcomeOf(result, "NetCash"));
    }
}
