using System.Globalization;
using RecDiffy.Results;
using RecDiffy.RulePacks.Trading;
using static RecDiffy.Tests.Issue73FormatOneGrid;

#pragma warning disable CS0618 // The replaced attributions are the release these tests compare the registered ones with.

namespace RecDiffy.Tests;

// Issue 73, decision D18: each example kind that docs/RESULTS.md gives for the format version 1 results that changed, as one hand-made
// trade, so that a kind the grid reaches by chance is also pinned by a case a reader can follow. Each trade is explained by the release
// (net cash WithinTolerance, attributed to the roots that moved), is a Break with no attribution in format version 1, and is a trade
// the rule of Issue73FormatOneRule says is unavailable. The same trade, with a tolerance beside "attributed" that accepts its
// difference, keeps the outcome the release gave.
public class Issue73FormatOneKindsTests
{
    private static readonly RuleRegistry Current = TradingRulePack.AddTo(RuleRegistry.CreateCore());

    private static readonly RuleRegistry Released = Current with
    {
        Attributions = AttributionRegistry.Empty.Register(new DomainNetCashAttribution()).Register(new ProRataToQuantityAttribution()),
    };

    private static readonly CultureInfo EnUs = CultureInfo.GetCultureInfo("en-US");

    // Trade A: only the fee moves, from 0.00 to 0.50. Trade B: only the price moves, from 10.00 to 10.01, and the fee is 0.50 on both rows.
    public static TheoryData<string, string, string, string, string, string, string, bool, string> Kinds => new()
    {
        { "a quantity no rule wrote", "Gated", "Compared", "Compared", "Compared", "Written", "Written", false, "N" },
        { "a price no rule wrote", "Compared", "Gated", "Compared", "Compared", "Written", "Written", false, "N" },
        { "an exempt accrued no rule wrote", "Compared", "Compared", "ExemptGated", "Compared", "Written", "Written", false, "N" },
        { "an exempt fee no rule wrote", "Compared", "Compared", "Compared", "ExemptGated", "Written", "Written", true, "N" },
        { "a quantity declared Text", "Text", "Compared", "Compared", "Compared", "Written", "Written", false, "Y" },
        { "a price declared Text", "Compared", "Text", "Compared", "Compared", "Written", "Written", false, "Y" },
        { "an accrued declared Text", "Compared", "Compared", "Text", "Compared", "Written", "Written", false, "Y" },
        { "a fee declared Text", "Compared", "Compared", "Compared", "Text", "Written", "Written", true, "Y" },
        { "a quantity read from a column the source lacks", "AbsentColumn", "Compared", "Compared", "Compared", "Written", "Written", false, "Y" },
        { "a price read from a column the source lacks", "Compared", "AbsentColumn", "Compared", "Compared", "Written", "Written", false, "Y" },
        { "an accrued read from a column the source lacks", "Compared", "Compared", "AbsentColumn", "Compared", "Written", "Written", false, "Y" },
        { "a fee read from a column the source lacks", "Compared", "Compared", "Compared", "AbsentColumn", "Written", "Written", true, "Y" },
        { "an asset class read from a column the source lacks", "Compared", "Compared", "Compared", "Compared", "AbsentColumn", "Written", false, "Y" },
        { "a side read from a column the source lacks, the fee the same", "Compared", "Compared", "Compared", "Compared", "Written", "AbsentColumn", true, "Y" },
        { "a side read from a column the source lacks, the fee moves", "Compared", "Compared", "Compared", "Compared", "Written", "AbsentColumn", false, "Y" },
        { "an asset class two exclusive rules did not reach", "Compared", "Compared", "Compared", "Compared", "TwoWriters", "Written", false, "Z" },
        { "a side two exclusive rules did not reach, the fee the same", "Compared", "Compared", "Compared", "Compared", "Written", "TwoWriters", true, "Z" },
    };

    private static Shape Shaped(string quantity, string price, string accrued, string fees, bool sibling, string asset, string side) =>
        new(Enum.Parse<Role>(quantity), Enum.Parse<Role>(price), Enum.Parse<Role>(accrued), Enum.Parse<Role>(fees), sibling, Enum.Parse<Selector>(asset), Enum.Parse<Selector>(side));

    private static Case Trade(Shape shape, bool priceMoves, string gate) =>
        new("1", shape, (100m, 100m), priceMoves ? (10m, 10.01m) : (10m, 10m), (5m, 5m), priceMoves ? (0.5m, 0.5m) : (0m, 0.5m), ("Equity", "Equity"), ("BUY", "BUY"), 0m, EnUs, (gate, gate));

    private static (Entry Was, Entry Now) Run(Case grid)
    {
        var batch = new Batch(0, grid.Shape, EnUs, false, [grid]);
        return (RunWith(Released, batch)!["C1"], RunWith(Current, batch)!["C1"]);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void The_release_explained_it_and_format_1_leaves_it_a_break_with_no_attribution(string kind, string quantity, string price, string accrued, string fees, string asset, string side, bool priceMoves, string gate)
    {
        var grid = Trade(Shaped(quantity, price, accrued, fees, false, asset, side), priceMoves, gate);

        var (was, now) = Run(grid);

        Assert.True(was.Fields["NetCash"].Outcome is FieldOutcome.WithinTolerance, kind + ": the release explained it");
        Assert.NotEmpty(was.Fields["NetCash"].AttributedTo);
        Assert.True(Issue73FormatOneRule.Unavailable(grid), kind + ": the rule says it is unavailable");
        Assert.True(Issue73FormatOneRule.IsBreakWithNoRoots(now.Fields["NetCash"]), kind + ": " + now.Fields["NetCash"]);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void The_same_trade_inside_the_tolerance_beside_attributed_keeps_the_outcome_the_release_gave(string kind, string quantity, string price, string accrued, string fees, string asset, string side, bool priceMoves, string gate)
    {
        var grid = Trade(Shaped(quantity, price, accrued, fees, true, asset, side), priceMoves, gate);

        var (was, now) = Run(grid);

        Assert.True(was.Fields["NetCash"].Outcome is FieldOutcome.WithinTolerance, kind + ": the release explained it");
        Assert.Equal(was.Fields["NetCash"], now.Fields["NetCash"]);
    }

    [Fact]
    public void A_trade_whose_inputs_are_all_established_is_explained_as_before()
    {
        var shape = Shaped("Compared", "Compared", "Compared", "Compared", false, "Written", "Written");
        var grid = Trade(shape, priceMoves: false, gate: "Y");

        var (was, now) = Run(grid);

        Assert.False(Issue73FormatOneRule.Unavailable(grid));
        Assert.Equal(FieldOutcome.WithinTolerance, now.Fields["NetCash"].Outcome);
        Assert.Equal(was.Fields["NetCash"], now.Fields["NetCash"]);
    }
}
