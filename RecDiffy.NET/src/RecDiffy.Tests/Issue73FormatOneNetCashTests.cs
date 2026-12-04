using RecDiffy.Results;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// Issue 73, decision D15. A format version 1 result is never more favourable than the release before the read contract gave,
// and where its outcome is the same, every other part of the result is the same too. A net cash term that is not a compared
// field of the entry (declared with role Identity, or not declared) is a Break, as it was, and the attribution still names the
// roots that moved. Format version 2 keeps the rule that a term that is established and equal on both sides contributes nothing.
// The columns are Id,Ref,Side,Kind,Qty,Px,Accrued,Fee,Net, and every profile declares a culture.
public class Issue73FormatOneNetCashTests
{
    private static readonly string[] Columns = ["Id", "Ref", "Side", "Kind", "Qty", "Px", "Accrued", "Fee", "Net"];

    private const string PriceWithinFiveCents = "\"Price\": { \"tolerance\": { \"absolute\": 0.05 } }";
    private const string FeesWithinOne = "\"Fees\": { \"tolerance\": { \"absolute\": 1 } }";
    private const string Net = "\"NetCash\": { \"tolerance\": { \"attributed\": \"trading.netCash\" } }";

    // A role for a term the profile declares, or null for a term it does not declare.
    private static string Profile(int version, string? accruedRole, string? feesRole)
    {
        string[] fields =
        [
            KeyField,
            "{ \"name\": \"Side\", \"type\": \"Symbol\", \"role\": \"Identity\" }",
            "{ \"name\": \"AssetClass\", \"type\": \"Symbol\", \"role\": \"Identity\" }",
            Field("Quantity", "Decimal", "Economic", 0),
            Field("Price", "Decimal", "Economic", 2),
            .. accruedRole is { } accrued ? [Field("Accrued", "Decimal", accrued, 2)] : Array.Empty<string>(),
            .. feesRole is { } fees ? [Field("Fees", "Decimal", fees, 2)] : Array.Empty<string>(),
            Field("NetCash", "Decimal", "Economic", 2),
        ];
        string[] parse =
        [
            Number("Qty", "Quantity"),
            Number("Px", "Price"),
            .. accruedRole is null ? Array.Empty<string>() : [Number("Accrued", "Accrued")],
            .. feesRole is null ? Array.Empty<string>() : [Number("Fee", "Fees")],
            Number("Net", "NetCash"),
        ];
        var diff = PriceWithinFiveCents + (feesRole is "Economic" ? ", " + FeesWithinOne : "") + ", " + Net;
        return Issue73ReadContractTests.Profile(version, Columns, fields, Side([KeyRule, Symbol("Side", "Side"), Symbol("Kind", "AssetClass")], parse), diff);
    }

    private static FieldDiff NetCash(int version, string? accruedRole, string? feesRole, string left, string right)
    {
        var table = TradeColumns + "\n";
        var result = SemanticsGroupAHarness.Run(Profile(version, accruedRole, feesRole), table + left, table + right);
        return Assert.Single(result.Entries.SelectMany(entry => entry.Diffs), diff => diff.Field.Name == "NetCash");
    }

    private const string Left = "L1,T1,BUY,Equity,100,10.00,0.00,0.00,1000.00";
    private const string Right = "R1,T1,BUY,Equity,100,10.01,0.00,0.00,1001.00";

    // MA1: the accrued is not compared and is 0.00 on both sides. Base gave Break, attributed to the price.
    [Fact]
    public void Format_1_an_accrued_that_is_not_compared_keeps_net_cash_a_break_attributed_to_the_price()
    {
        var diff = NetCash(1, "Identity", "Economic", Left, Right);

        Assert.Equal(FieldOutcome.Break, diff.Outcome);
        Assert.Equal(["Price"], diff.AttributedTo, StringComparer.Ordinal);
    }

    // MA3: the profile declares neither the accrued nor the fees.
    [Fact]
    public void Format_1_a_profile_that_declares_neither_accrued_nor_fees_keeps_net_cash_a_break_attributed_to_the_price()
    {
        var diff = NetCash(1, null, null, Left, Right);

        Assert.Equal(FieldOutcome.Break, diff.Outcome);
        Assert.Equal(["Price"], diff.AttributedTo, StringComparer.Ordinal);
    }

    // MA7: the fees are not compared and differ by 0.50, which explains the net cash move. The outcome is a Break either way, so
    // the attribution is what base named.
    [Fact]
    public void Format_1_a_break_that_stays_a_break_names_the_roots_that_moved_as_it_did()
    {
        var diff = NetCash(1, "Economic", "Identity", Left, "R1,T1,BUY,Equity,100,10.01,0.00,0.50,1001.50");

        Assert.Equal(FieldOutcome.Break, diff.Outcome);
        Assert.Equal(["Price"], diff.AttributedTo, StringComparer.Ordinal);
    }

    [Fact]
    public void Format_2_an_accrued_that_is_not_compared_and_is_the_same_on_both_sides_contributes_nothing()
    {
        var diff = NetCash(2, "Identity", "Economic", Left, Right);

        Assert.Equal(FieldOutcome.WithinTolerance, diff.Outcome);
        Assert.Equal(["Price"], diff.AttributedTo, StringComparer.Ordinal);
    }

    [Fact]
    public void Format_2_a_profile_that_declares_neither_accrued_nor_fees_explains_a_price_inside_its_tolerance()
    {
        var diff = NetCash(2, null, null, Left, Right);

        Assert.Equal(FieldOutcome.WithinTolerance, diff.Outcome);
        Assert.Equal(["Price"], diff.AttributedTo, StringComparer.Ordinal);
    }

    [Fact]
    public void Format_2_fees_that_are_not_compared_and_differ_leave_net_cash_a_break_with_no_attribution()
    {
        var diff = NetCash(2, "Economic", "Identity", Left, "R1,T1,BUY,Equity,100,10.01,0.00,0.50,1001.50");

        Assert.Equal(FieldOutcome.Break, diff.Outcome);
        Assert.Empty(diff.AttributedTo);
    }
}
