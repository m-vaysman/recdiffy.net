using RecDiffy.Results;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// A1. An explanation needs compared roots: a field whose attribution roots were not compared keeps its own outcome.
public class SemanticsGroupA1Tests
{
    // E1. Quantity is never compared. Fees differ and are attributed pro rata to Quantity.
    [Fact]
    public void A_difference_attributed_to_a_root_that_was_not_compared_is_still_a_break()
    {
        var profile = Profile(
            [KeyField, Field("Quantity", "Decimal", "Economic", 0), Field("Fees", "Decimal", "Economic", 2)],
            Side([KeyRule], [Number("Qty", "Quantity"), Number("Fee", "Fees")]),
            "\"Quantity\": { \"applicableWhen\": " + NeverHolds + " }, \"Fees\": { \"attributed\": \"trading.proRataToQuantity\" }");

        var result = Run(profile, "Id,Ref,Qty,Fee\nL1,T1,10,1.00", "Id,Ref,Qty,Fee\nR1,T1,20,2.00");

        Assert.Equal(FieldOutcome.Break, OutcomeOf(result, "Fees"));
        Assert.Equal("Matched/Break Fees:Break:1.00:[]", Describe(result));
    }

    // E3. Quantity is never compared. Net cash differs by a million and the only compared root is a cent inside tolerance.
    [Fact]
    public void Net_cash_is_a_break_when_a_root_was_not_compared()
    {
        var profile = Profile(
            TradeProfileFields,
            TradeSide,
            "\"Quantity\": { \"applicableWhen\": " + NeverHolds + " }, \"Fees\": { \"tolerance\": { \"absolute\": 0.01 } }, " + NetCashDiff);

        var result = Run(
            profile,
            TradeColumns + "\nL1,T1,BUY,Equity,10000,100.00,0,10.00,1000010.00",
            TradeColumns + "\nR1,T1,BUY,Equity,20000,100.00,0,10.01,2000010.01");

        Assert.Equal(FieldOutcome.Break, OutcomeOf(result, "NetCash"));
        Assert.Equal(FieldOutcome.WithinTolerance, OutcomeOf(result, "Fees"));
    }

    // The control: when the root is compared the explanation still applies and the field takes the root's outcome.
    [Fact]
    public void A_difference_attributed_to_a_compared_root_still_takes_the_root_outcome()
    {
        var profile = Profile(
            [KeyField, Field("Quantity", "Decimal", "Economic", 0), Field("Fees", "Decimal", "Economic", 2)],
            Side([KeyRule], [Number("Qty", "Quantity"), Number("Fee", "Fees")]),
            "\"Quantity\": { \"tolerance\": { \"absolute\": 20 } }, \"Fees\": { \"attributed\": \"trading.proRataToQuantity\" }");

        var result = Run(profile, "Id,Ref,Qty,Fee\nL1,T1,10,1.00", "Id,Ref,Qty,Fee\nR1,T1,20,2.00");

        Assert.Equal(FieldOutcome.WithinTolerance, OutcomeOf(result, "Fees"));
    }
}
