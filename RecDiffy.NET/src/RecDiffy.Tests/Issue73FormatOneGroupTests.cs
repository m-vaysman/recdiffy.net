using System.Globalization;
using RecDiffy.Results;
using RecDiffy.RulePacks.Trading;
using static RecDiffy.Tests.Issue73FormatOneGrid;
using static RecDiffy.Tests.SemanticsGroupAHarness;

#pragma warning disable CS0618 // The replaced attributions are the release these tests compare the registered ones with.

namespace RecDiffy.Tests;

// Issue 73, decision D19: the row the rule of docs/RESULTS.md reads, for an entry that combines several rows on a side. Each case is a
// hand-made trade of two left rows (60 and 40 units) against one right row (100 units) through match.groupSum, in format version 1 with a
// declared culture. The entry compares the combined left row: its prices, accrued and fees are the members' sums, a text the members
// disagree on is unknown, and a sum with an empty member after a valued one is unknown. Format version 1 still reports a sum whose first
// member (the lowest row key) is blank as a blank the source states, as it always did. Each case is run twice, through the attributions
// that ran before the read contract and through the registered ones, and the release's outcome and roots are compared with the head's.
public class Issue73FormatOneGroupTests
{
    private static readonly RuleRegistry Current = TradingRulePack.AddTo(RuleRegistry.CreateCore());

    private static readonly RuleRegistry Released = Current with
    {
        Attributions = AttributionRegistry.Empty.Register(new DomainNetCashAttribution()).Register(new ProRataToQuantityAttribution()),
    };

    private static readonly CultureInfo EnUs = CultureInfo.GetCultureInfo("en-US");

    private static readonly string[] Columns = ["Id", "Ref", "Blk", "Gate", "Sd", "Kind", "Qty", "Px", "Accr", "Fee", "Net"];

    // What each of the three rows holds in a field: the first left member, the second left member and the right row.
    private sealed record Triple(string First, string Second, string Right)
    {
        public static Triple Same(string value) => new(value, value, value);
    }

    // A trade: the compared prices add up to 10.00 on the left and 10.01 on the right, so net cash moves by 1.00 through the price (inside its tolerance of 0.05),
    // plus whatever the accrued and the fees add. Amounts are text, so that a blank is a blank cell.
    private sealed record Trade(Triple Asset, Triple Side, Triple Accrued, Triple Fees, decimal NetMove, string Gate = "Y");

    private static readonly Triple Equity = Triple.Same("Equity");

    private static readonly Triple Buy = Triple.Same("BUY");

    private static readonly Triple Nothing = Triple.Same("");

    // Trade with everything agreeing: the prices add up, accrued 2.50 and 2.50 against 5.50, fees 0.25 and 0.25 against 0.50.
    private static readonly Trade Friendly = new(Equity, Buy, new Triple("2.50", "2.50", "5.50"), new Triple("0.25", "0.25", "0.50"), 1.50m);

    private static readonly Triple FeeBlankThenHalf = new("", "0.50", "0.50");

    private sealed record NetCashResult(FieldOutcome Outcome, string Roots);

    private static string Money(decimal amount) => amount.ToString("0.00", EnUs);

    private static string Profile(string accrued, string fees, Own? own, bool attributed = true)
    {
        var gated = own is { Conditional: true };
        string[] fields =
        [
            KeyField,
            Field("Block", "Symbol", "Identity"),
            Field("Side", "Symbol", "Identity"),
            Field("AssetClass", "Symbol", "Identity"),
            .. gated ? [Field("Gate", "Symbol", "Identity")] : Array.Empty<string>(),
            Field("Quantity", "Decimal", "Economic", 0),
            Field("Price", "Decimal", "Economic", 2),
            Field("Accrued", "Decimal", "Economic", 2),
            Field("Fees", "Decimal", "Economic", 2),
            Field("NetCash", "Decimal", "Economic", 2),
        ];
        string[] identify = [KeyRule, Symbol("Blk", "Block"), Symbol("Sd", "Side"), Symbol("Kind", "AssetClass"), .. gated ? [Symbol("Gate", "Gate")] : Array.Empty<string>()];
        string[] parse = [Number("Qty", "Quantity"), Number("Px", "Price"), Number("Accr", "Accrued"), Number("Fee", "Fees"), Number("Net", "NetCash")];
        string Term(string role, string name) =>
            role is "Exempt" ? $"\"{name}\": {{ \"applicableWhen\": {NeverHolds} }}, " : $"\"{name}\": {{ \"tolerance\": {{ \"absolute\": 1 }} }}, ";
        var net = (own, attributed) switch
        {
            ({ } tolerance, true) => $"\"NetCash\": {{ \"attributed\": \"trading.netCash\", \"tolerance\": {tolerance.Json} }}",
            ({ } tolerance, false) => $"\"NetCash\": {{ \"tolerance\": {tolerance.Json} }}",
            (null, true) => "\"NetCash\": { \"tolerance\": { \"attributed\": \"trading.netCash\" } }",
            (null, false) => "\"NetCash\": { }",
        };
        var diff = "\"Quantity\": { \"tolerance\": { \"absolute\": 1 } }, \"Price\": { \"tolerance\": { \"absolute\": 0.05 } }, " + Term(accrued, "Accrued") + Term(fees, "Fees") + net;
        var side = Side(identify, parse);
        return "{ \"formatVersion\": 1, \"profileId\": \"issue-73-group\", \"version\": \"1.0.0\", \"culture\": \"en-US\",\n"
            + "  \"sources\": { \"left\": { \"rowKey\": \"Id\" }, \"right\": { \"rowKey\": \"Id\" } },\n"
            + "  \"fields\": [ " + string.Join(", ", fields) + " ],\n"
            + "  \"normalization\": { \"left\": " + side + ", \"right\": " + side + " },\n"
            + "  \"paths\": [ { \"id\": \"all\", \"route\": { \"rule\": \"route.all\" }, \"passes\": [ { \"id\": \"P1\", \"pass\": \"match.naturalKey\", \"key\": [ \"TradeId\" ] }, "
            + "{ \"id\": \"P2\", \"pass\": \"match.groupSum\", \"block\": [ \"Block\" ], \"conserve\": [ \"Quantity\" ], \"many\": \"left\" } ],\n"
            + "    \"diff\": { \"fields\": { " + diff + " } } } ]\n}";
    }

    private static string[][] Rows(Trade trade, bool left)
    {
        string[] Row(string id, string reference, int at, string quantity, string price, string net) =>
            [id, reference, "B1", trade.Gate, At(trade.Side, at), At(trade.Asset, at), quantity, price, At(trade.Accrued, at), At(trade.Fees, at), net];
        return left
            ? [Row("L1a", "A1", 0, "60", "5.00", "6000.00"), Row("L1b", "C1", 1, "40", "5.00", "4000.00")]
            : [Row("R1", "D1", 2, "100", "10.01", Money(10_000m + trade.NetMove))];
    }

    private static string At(Triple triple, int index) => index switch { 0 => triple.First, 1 => triple.Second, _ => triple.Right };

    private static RecordSource Source(string name, string[][] rows)
    {
        var map = Columns.Select((column, index) => (column, index))
            .Aggregate(new SourceMap<string[]>(), (acc, pair) => acc.Text(pair.column, row => row[pair.index].Length == 0 ? null : row[pair.index]));
        return RecordSources.FromObjects(name, rows, map);
    }

    private static NetCashResult NetCashOf(RuleRegistry registry, string profile, Trade trade)
    {
        var compiled = Reconciler.Compile(ProfileDocument.Parse(profile), registry);
        var result = Reconciler.Run(compiled, Source("left", Rows(trade, left: true)), Source("right", Rows(trade, left: false)), ReferenceDataSet.Empty);
        var entry = Assert.Single(result.Entries);
        Assert.Equal(Alignment.Matched, entry.Alignment);
        Assert.Equal(Composition.ManyToOne, entry.Composition);
        return entry.Diffs.SingleOrDefault(diff => diff.Field.Name is "NetCash") is { } found
            ? new NetCashResult(found.Outcome, string.Join("+", found.AttributedTo))
            : new NetCashResult(FieldOutcome.Exact, "");
    }

    private static (NetCashResult Was, NetCashResult Now) Both(string profile, Trade trade) => (NetCashOf(Released, profile, trade), NetCashOf(Current, profile, trade));

    private static void AssertExplainedByTheReleaseAndNowABreak(string profile, Trade trade, string roots)
    {
        var (was, now) = Both(profile, trade);
        Assert.Equal(new NetCashResult(FieldOutcome.WithinTolerance, roots), was);
        Assert.Equal(new NetCashResult(FieldOutcome.Break, ""), now);
    }

    private static void AssertAsTheReleaseGave(string profile, Trade trade, string roots)
    {
        var (was, now) = Both(profile, trade);
        Assert.Equal(new NetCashResult(FieldOutcome.WithinTolerance, roots), was);
        Assert.Equal(was, now);
    }

    [Fact]
    public void Members_that_disagree_on_the_asset_class_leave_the_combined_row_without_one_and_net_cash_is_a_break_with_no_roots()
    {
        var trade = Friendly with { Asset = new Triple("Equity", "Bond", "Equity"), Accrued = Nothing, Fees = Nothing, NetMove = 1.00m };

        AssertExplainedByTheReleaseAndNowABreak(Profile("Compared", "Compared", null), trade, "Price");
    }

    [Fact]
    public void Members_that_disagree_on_the_side_with_the_fee_moving_leave_the_combined_row_without_one_and_net_cash_is_a_break_with_no_roots()
    {
        var trade = Friendly with { Side = new Triple("BUY", "SELL", "BUY"), Accrued = Nothing, Fees = new Triple("0.00", "0.00", "0.50"), NetMove = 1.50m };

        AssertExplainedByTheReleaseAndNowABreak(Profile("Compared", "Compared", null), trade, "Price+Fees");
    }

    [Fact]
    public void An_exempt_accrued_sum_with_an_empty_member_after_a_valued_one_is_not_established_and_net_cash_is_a_break_with_no_roots()
    {
        var trade = Friendly with { Accrued = new Triple("2.50", "", ""), Fees = Nothing, NetMove = 1.00m };

        AssertExplainedByTheReleaseAndNowABreak(Profile("Exempt", "Compared", null), trade, "Price");
    }

    [Fact]
    public void A_compared_accrued_sum_with_an_empty_member_after_a_valued_one_is_not_established_either()
    {
        var trade = Friendly with { Accrued = new Triple("2.50", "", ""), Fees = Nothing, NetMove = 1.00m };

        AssertExplainedByTheReleaseAndNowABreak(Profile("Compared", "Compared", null), trade, "Price");
    }

    [Fact]
    public void An_exempt_fee_blank_on_the_first_member_and_half_on_the_second_against_half_on_the_right_reads_a_stated_blank_against_half_and_is_a_break_with_no_roots()
    {
        var trade = Friendly with { Accrued = Nothing, Fees = FeeBlankThenHalf, NetMove = 1.50m };

        AssertExplainedByTheReleaseAndNowABreak(Profile("Compared", "Exempt", null), trade, "Price");
    }

    [Fact]
    public void A_fee_blank_on_both_members_and_on_the_right_is_established_and_net_cash_is_as_the_release_gave()
    {
        var trade = Friendly with { Accrued = Nothing, Fees = Nothing, NetMove = 1.00m };

        AssertAsTheReleaseGave(Profile("Compared", "Exempt", null), trade, "Price");
        AssertAsTheReleaseGave(Profile("Compared", "Compared", null), trade, "Price");
    }

    [Fact]
    public void A_group_whose_members_agree_and_whose_inputs_are_all_established_is_explained_as_before_roots_included()
    {
        AssertAsTheReleaseGave(Profile("Compared", "Compared", null), Friendly, "Price+Accrued");
    }

    [Fact]
    public void A_break_case_with_its_difference_inside_an_unconditional_tolerance_beside_attributed_is_as_the_release_gave()
    {
        var trade = Friendly with { Asset = new Triple("Equity", "Bond", "Equity"), Accrued = Nothing, Fees = Nothing, NetMove = 1.00m };

        AssertAsTheReleaseGave(Profile("Compared", "Compared", Own.Plain), trade, "Price");
        AssertAsTheReleaseGave(Profile("Compared", "Compared", Own.RelativeOnly), trade, "Price");
    }

    [Fact]
    public void A_break_case_with_a_tolerance_beside_attributed_whose_when_does_not_hold_is_a_break_with_no_roots()
    {
        var disagree = Friendly with { Asset = new Triple("Equity", "Bond", "Equity"), Accrued = Nothing, Fees = Nothing, NetMove = 1.00m };

        AssertExplainedByTheReleaseAndNowABreak(Profile("Compared", "Compared", Own.ConditionalAbsolute), disagree with { Gate = "N" }, "Price");
        AssertAsTheReleaseGave(Profile("Compared", "Compared", Own.ConditionalAbsolute), disagree with { Gate = "Y" }, "Price");
    }

    // The combined row is what the result reports for the entry (IReconciliationResult.Projection), and it is the row the rule reads.
    private static CanonicalRow CombinedLeftRow(string profile, Trade trade)
    {
        var compiled = Reconciler.Compile(ProfileDocument.Parse(profile), Current);
        var result = Reconciler.Run(compiled, Source("left", Rows(trade, left: true)), Source("right", Rows(trade, left: false)), ReferenceDataSet.Empty);
        return result.Projection(Assert.Single(result.Entries).Id, RecDiffy.Side.Left);
    }

    [Fact]
    public void The_row_the_rule_reads_is_the_combined_row_the_result_reports()
    {
        var profile = Profile("Exempt", "Exempt", null);
        var assetClass = CombinedLeftRow(profile, Friendly with { Asset = new Triple("Equity", "Bond", "Equity") })["AssetClass"];
        var side = CombinedLeftRow(profile, Friendly with { Side = new Triple("BUY", "SELL", "BUY") })["Side"];
        var accruedAfterAValue = CombinedLeftRow(profile, Friendly with { Accrued = new Triple("2.50", "", "") })["Accrued"];
        var feesAfterABlank = CombinedLeftRow(profile, Friendly with { Fees = FeeBlankThenHalf })["Fees"];
        var feesBothBlank = CombinedLeftRow(profile, Friendly with { Fees = Nothing })["Fees"];
        var agreed = CombinedLeftRow(profile, Friendly)["Accrued"];

        Assert.Equal((true, EmptyReason.MembersDisagree), (assetClass.IsNull, assetClass.Reason));
        Assert.Equal((true, EmptyReason.MembersDisagree), (side.IsNull, side.Reason));
        Assert.Equal((true, EmptyReason.IncompleteSum), (accruedAfterAValue.IsNull, accruedAfterAValue.Reason));
        Assert.Equal((true, EmptyReason.BlankInSource), (feesAfterABlank.IsNull, feesAfterABlank.Reason));
        Assert.Equal((true, EmptyReason.BlankInSource), (feesBothBlank.IsNull, feesBothBlank.Reason));
        Assert.Equal((false, 5.00m), (agreed.IsNull, agreed.Number));
    }

    // The twin of a case, with no "attributed" beside net cash, is what the field would be without it.
    [Fact]
    public void Net_cash_of_the_same_group_without_attributed_is_a_break_exactly_where_its_own_tolerance_does_not_accept_the_difference()
    {
        var disagree = Friendly with { Asset = new Triple("Equity", "Bond", "Equity"), Accrued = Nothing, Fees = Nothing, NetMove = 1.00m };
        var cases = new (Own? Own, string Gate, FieldOutcome Twin)[]
        {
            (null, "Y", FieldOutcome.Break),
            (Own.Plain, "Y", FieldOutcome.WithinTolerance),
            (Own.ConditionalAbsolute, "Y", FieldOutcome.WithinTolerance),
            (Own.ConditionalAbsolute, "N", FieldOutcome.Break),
            (Own.RelativeOnly, "Y", FieldOutcome.WithinTolerance),
            (new Own(0.25m, null, false), "Y", FieldOutcome.Break),
        };

        foreach (var (own, gate, twin) in cases)
            Assert.Equal(twin, NetCashOf(Current, Profile("Compared", "Compared", own, attributed: false), disagree with { Gate = gate }).Outcome);
    }
}
