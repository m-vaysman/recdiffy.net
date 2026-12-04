using System.Reflection;
using RecDiffy.Results;
using RecDiffy.RulePacks.Trading;
using RecDiffy.Rules;

namespace RecDiffy.Tests;

// Issue 73, the attribution input contract, one piece at a time: the net cash attribution that replaces the one that took
// the asset class and side from one row and read an unknown as zero, the cause of an unresolved explanation, and an
// attribution that declares no inputs.
public class Issue73AttributionTermsTests
{
    private static readonly RuleRegistry Trading = TradingRulePack.AddTo(RuleRegistry.CreateCore());
    private static readonly IAttribution NetCash = Trading.Attributions.Find("trading.netCash")!;
    private static readonly FieldDeclaration Cash = new("NetCash", FieldType.Decimal, FieldRole.Economic, 2);

    [Fact]
    public void The_registered_net_cash_attribution_is_the_replacement_under_the_same_name()
    {
        Assert.IsType<AcceptedTermsNetCashAttribution>(NetCash);
        Assert.Equal("trading.netCash", NetCash.Name);
        Assert.Equal(["Quantity", "Price"], NetCash.Roots, StringComparer.Ordinal);
        Assert.Equal(AttributionStage.Finished, NetCash.Stage);
    }

    [Fact]
    public void The_attribution_it_replaces_is_obsolete()
    {
#pragma warning disable CS0618 // The test names the replaced type to read its tag.
        var tag = typeof(DomainNetCashAttribution).GetCustomAttribute<ObsoleteAttribute>();
#pragma warning restore CS0618
        Assert.NotNull(tag);
        Assert.Contains("AcceptedTermsNetCashAttribution", tag.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Net_cash_is_explained_by_a_rate_move_when_every_input_is_stated()
    {
        var left = Trade(Side.Left, "Equity", "BUY", quantity: 1_000_000m, price: 1.2705m, netCash: 1_270_500m);
        var right = Trade(Side.Right, "Equity", "BUY", quantity: 1_000_000m, price: 1.2706m, netCash: 1_270_600m);

        Assert.True(NetCash.Explains(left, right, Cash, 100m, MidpointMode.ToEven));
    }

    [Theory]
    [InlineData("Bond", "-5000", true)]
    [InlineData("Equity", "-5000", false)]
    [InlineData("Equity", "-500000", true)]
    [InlineData("Forward", "-500000", true)]
    [InlineData("Swap", "-500000", true)]
    [InlineData("Corporate", "-500000", true)]
    [InlineData("BOND", "-5000", false)]
    [InlineData("Bond ", "-5000", false)]
    public void Net_cash_divides_a_bond_principal_by_100_and_prices_no_other_class_per_100(string asset, string delta, bool explained) =>
        Assert.Equal(explained, NetCash.Explains(
            Trade(Side.Left, asset, "BUY", quantity: 1_000_000m, price: 100m, netCash: 1_000_000m),
            Trade(Side.Right, asset, "BUY", quantity: 1_000_000m, price: 99.5m, netCash: 995_000m),
            Cash,
            decimal.Parse(delta, System.Globalization.CultureInfo.InvariantCulture),
            MidpointMode.ToEven));

    [Fact]
    public void Net_cash_takes_the_asset_class_from_neither_row_alone()
    {
        var onlyLeft = Trade(Side.Left, "Bond", "BUY", quantity: 1_000_000m, price: 100m, netCash: 1_000_000m);
        var rightWithout = Without(Trade(Side.Right, "Bond", "BUY", quantity: 1_000_000m, price: 99.5m, netCash: 995_000m), "AssetClass");
        var onlyRight = Trade(Side.Right, "Bond", "BUY", quantity: 1_000_000m, price: 99.5m, netCash: 995_000m);
        var leftWithout = Without(Trade(Side.Left, "Bond", "BUY", quantity: 1_000_000m, price: 100m, netCash: 1_000_000m), "AssetClass");

        Assert.False(NetCash.Explains(onlyLeft, rightWithout, Cash, -5_000m, MidpointMode.ToEven));
        Assert.False(NetCash.Explains(leftWithout, onlyRight, Cash, -5_000m, MidpointMode.ToEven));
        Assert.False(NetCash.Explains(
            Trade(Side.Left, "Bond", "BUY", quantity: 1_000_000m, price: 100m, netCash: 1_000_000m),
            Trade(Side.Right, "Equity", "BUY", quantity: 1_000_000m, price: 99.5m, netCash: 995_000m),
            Cash,
            -5_000m,
            MidpointMode.ToEven));
    }

    [Fact]
    public void Net_cash_does_not_price_an_empty_asset_class_per_unit()
    {
        var left = Blank(Trade(Side.Left, "Equity", "BUY", quantity: 100m, price: 10m, netCash: 1_000m), "AssetClass", FieldType.Symbol);
        var right = Blank(Trade(Side.Right, "Equity", "BUY", quantity: 101m, price: 10m, netCash: 1_010m), "AssetClass", FieldType.Symbol);

        Assert.False(NetCash.Explains(left, right, Cash, 10m, MidpointMode.ToEven));
    }

    [Theory]
    [InlineData("SELL", "0.02", true)]
    [InlineData("REC", "0.02", true)]
    [InlineData("REC_FIXED", "0.02", true)]
    [InlineData("BUY", "-0.02", true)]
    [InlineData("BUY", "0.02", false)]
    public void Net_cash_subtracts_the_fee_on_a_sell(string side, string delta, bool explained) =>
        Assert.Equal(explained, NetCash.Explains(
            Fees(Trade(Side.Left, "Equity", side, netCash: 1000m), 67.50m),
            Fees(Trade(Side.Right, "Equity", side, netCash: 1000.02m), 67.48m),
            Cash,
            decimal.Parse(delta, System.Globalization.CultureInfo.InvariantCulture),
            MidpointMode.ToEven));

    [Fact]
    public void Net_cash_takes_the_side_from_neither_row_alone()
    {
        var left = Fees(Trade(Side.Left, "Equity", "SELL", netCash: 1000m), 67.50m);
        var right = Fees(Trade(Side.Right, "Equity", "SELL", netCash: 1000.02m), 67.48m);

        Assert.True(NetCash.Explains(left, right, Cash, 0.02m, MidpointMode.ToEven));
        Assert.False(NetCash.Explains(left, Without(right, "Side"), Cash, 0.02m, MidpointMode.ToEven));
        Assert.False(NetCash.Explains(Without(left, "Side"), right, Cash, 0.02m, MidpointMode.ToEven));
        Assert.False(NetCash.Explains(left, Fees(Trade(Side.Right, "Equity", "BUY", netCash: 1000.02m), 67.48m), Cash, 0.02m, MidpointMode.ToEven));
    }

    [Fact]
    public void Net_cash_needs_no_side_when_the_fees_are_the_same_on_both_sides()
    {
        var left = Blank(Fees(Trade(Side.Left, "Equity", "BUY", quantity: 100m, price: 10m, netCash: 1_000m), 5m), "Side", FieldType.Symbol);
        var right = Blank(Fees(Trade(Side.Right, "Equity", "BUY", quantity: 101m, price: 10m, netCash: 1_010m), 5m), "Side", FieldType.Symbol);

        Assert.True(NetCash.Explains(left, right, Cash, 10m, MidpointMode.ToEven));
    }

    [Fact]
    public void Net_cash_cannot_sign_a_fee_that_moved_when_the_side_is_blank()
    {
        var left = Blank(Fees(Trade(Side.Left, "Equity", "BUY", netCash: 1_000m), 5.00m), "Side", FieldType.Symbol);
        var right = Blank(Fees(Trade(Side.Right, "Equity", "BUY", netCash: 1_000.01m), 5.01m), "Side", FieldType.Symbol);

        Assert.False(NetCash.Explains(left, right, Cash, 0.01m, MidpointMode.ToEven));
    }

    // The old test counted a missing accrued as zero. A missing value on one row is not a value, and no rule wrote it.
    [Fact]
    public void Net_cash_does_not_count_an_accrued_nothing_wrote_as_zero()
    {
        var left = Accrued(Trade(Side.Left, "Equity", "BUY", netCash: 10m), 10m);
        var right = Without(Trade(Side.Right, "Equity", "BUY", netCash: 0m), "Accrued");

        Assert.False(NetCash.Explains(left, right, Cash, -10m, MidpointMode.ToEven));
    }

    [Theory]
    [InlineData(EmptyReason.Unreadable)]
    [InlineData(EmptyReason.ErasedByRule)]
    [InlineData(EmptyReason.NeverWritten)]
    [InlineData(EmptyReason.ColumnAbsent)]
    [InlineData(EmptyReason.ConditionUnknown)]
    [InlineData(EmptyReason.MembersDisagree)]
    public void Net_cash_does_not_count_an_unknown_input_as_zero(EmptyReason reason)
    {
        var left = Unknown(Trade(Side.Left, "Equity", "BUY", quantity: 100m, price: 10m, netCash: 1_000m), "Accrued", reason);
        var right = Unknown(Trade(Side.Right, "Equity", "BUY", quantity: 101m, price: 10m, netCash: 1_010m), "Accrued", reason);

        Assert.False(NetCash.Explains(left, right, Cash, 10m, MidpointMode.ToEven));
    }

    [Fact]
    public void Net_cash_counts_a_blank_the_source_states_as_nothing_added()
    {
        var left = Blank(Trade(Side.Left, "Equity", "BUY", quantity: 100m, price: 10m, netCash: 1_000m), "Accrued", FieldType.Decimal);
        var right = Blank(Trade(Side.Right, "Equity", "BUY", quantity: 101m, price: 10m, netCash: 1_010m), "Accrued", FieldType.Decimal);

        Assert.True(NetCash.Explains(left, right, Cash, 10m, MidpointMode.ToEven));
        Assert.True(NetCash.Explains(Accrued(Trade(Side.Left, "Equity", "BUY", quantity: 100m, price: 10m, netCash: 1_000m), 0m), right, Cash, 10m, MidpointMode.ToEven));
        Assert.False(NetCash.Explains(Accrued(Trade(Side.Left, "Equity", "BUY", quantity: 100m, price: 10m, netCash: 1_000m), 5m), right, Cash, 10m, MidpointMode.ToEven));
    }

    [Fact]
    public void Net_cash_is_not_explained_when_it_is_missing_on_either_row()
    {
        var left = Trade(Side.Left, "Equity", "BUY", quantity: 100m, price: 10m, netCash: 1_000m);
        var right = Without(Trade(Side.Right, "Equity", "BUY", quantity: 101m, price: 10m, netCash: 1_010m), "NetCash");

        Assert.False(NetCash.Explains(left, right, Cash, 10m, MidpointMode.ToEven));
    }

    [Fact]
    public void Net_cash_leaves_a_principal_past_the_decimal_range_unexplained()
    {
        const decimal huge = 79_228_162_514_264_337_593_543_950_335m;

        Assert.False(NetCash.Explains(
            Trade(Side.Left, "Equity", "BUY", quantity: huge, price: 2m, netCash: 0m),
            Trade(Side.Right, "Equity", "BUY", quantity: 1m, price: 1m, netCash: 0m),
            Cash,
            0m,
            MidpointMode.ToEven));
    }

    // The outcome is the worst of the inputs that moved. An input that did not move, or that the profile did not compare, adds nothing.
    [Fact]
    public void Net_cash_takes_the_worst_outcome_of_the_inputs_that_moved()
    {
        Assert.Equal(
            FieldOutcome.WithinTolerance,
            NetCash.Outcome(Roots(("Quantity", FieldOutcome.Exact), ("Price", FieldOutcome.WithinTolerance), ("Accrued", FieldOutcome.NotCompared), ("Fees", FieldOutcome.Exact))));
        Assert.Equal(
            FieldOutcome.Break,
            NetCash.Outcome(Roots(("Quantity", FieldOutcome.WithinTolerance), ("Price", FieldOutcome.Exact), ("Accrued", FieldOutcome.Break), ("Fees", FieldOutcome.Exact))));
        Assert.Equal(
            FieldOutcome.Break,
            NetCash.Outcome(Roots(("Quantity", FieldOutcome.Exact), ("Price", FieldOutcome.Exact), ("Accrued", FieldOutcome.Exact), ("Fees", FieldOutcome.Exact))));
    }

    [Fact]
    public void Net_cash_ignores_an_input_that_is_not_a_step()
    {
        Assert.Equal(
            FieldOutcome.WithinTolerance,
            NetCash.Outcome(Roots(("Quantity", FieldOutcome.WithinTolerance), ("Price", FieldOutcome.Exact), ("Fees", FieldOutcome.Exact))));
    }

    [Fact]
    public void Net_cash_names_the_moved_inputs_in_a_fixed_order_whatever_the_step_order() =>
        Assert.Equal(
            ["Quantity", "Accrued", "Fees"],
            NetCash.AttributedTo(Roots(("Fees", FieldOutcome.Break), ("Accrued", FieldOutcome.WithinTolerance), ("Price", FieldOutcome.NotCompared), ("Quantity", FieldOutcome.Break))),
            StringComparer.Ordinal);

    // Pro rata to quantity reads Quantity and the field it explains, takes no value from one side alone and treats no unknown as zero.
    [Fact]
    public void Pro_rata_to_quantity_already_meets_the_contract()
    {
        var proRata = Trading.Attributions.Find("trading.proRataToQuantity")!;
        var accrued = new FieldDeclaration("Accrued", FieldType.Decimal, FieldRole.Economic, 2);

        Assert.False(proRata.Explains(Trade(Side.Left, "Bond", "BUY", quantity: 10m), Without(Accrued(Trade(Side.Right, "Bond", "BUY", quantity: 8m), 5m), "Quantity"), accrued, 0m, MidpointMode.ToEven));
        Assert.False(proRata.Explains(Accrued(Trade(Side.Left, "Bond", "BUY", quantity: 10m), 10m), Unknown(Trade(Side.Right, "Bond", "BUY", quantity: 8m), "Accrued", EmptyReason.Unreadable), accrued, 0m, MidpointMode.ToEven));
        Assert.True(proRata.Explains(Accrued(Trade(Side.Left, "Bond", "BUY", quantity: 10m), 10m), Accrued(Trade(Side.Right, "Bond", "BUY", quantity: 8m), 8m), accrued, -2m, MidpointMode.ToEven));
    }

    private static readonly string[] Identity = [SemanticsGroupAHarness.KeyRule, SemanticsGroupAHarness.Symbol("Side", "Side"), SemanticsGroupAHarness.Symbol("Kind", "AssetClass")];

    // Accrued is declared and compared, and only a BUY trade writes it, so a SELL trade leaves it unknown.
    private static string SideWithAccruedForBuys => SemanticsGroupAHarness.Side(
        Identity,
        [
            SemanticsGroupAHarness.Number("Qty", "Quantity"),
            SemanticsGroupAHarness.Number("Px", "Price"),
            Issue73ReadContractTests.Call("decimal.parse", "\"from\": \"Accrued\", \"to\": \"Accrued\"", Issue73ReadContractTests.Equal("Side", "BUY")),
            SemanticsGroupAHarness.Number("Fee", "Fees"),
            SemanticsGroupAHarness.Number("Net", "NetCash"),
        ]);

    private const string UnknownAccruedDiff = "\"Price\": { \"tolerance\": { \"absolute\": 0.01 } }, \"NetCash\": { \"tolerance\": { \"attributed\": \"trading.netCash\" } }";

    private static IReconciliationResult RunUnknownAccrued(int version, string diff) =>
        SemanticsGroupAHarness.Run(
            Issue73ReadContractTests.Profile(
                version,
                ["Id", "Ref", "Side", "Kind", "Qty", "Px", "Accrued", "Fee", "Net"],
                Issue73ReadContractTests.TradeFields,
                SideWithAccruedForBuys,
                diff),
            SemanticsGroupAHarness.TradeColumns + "\nL1,T1,SELL,Equity,100,10.00,0.00,0.00,1000.00",
            SemanticsGroupAHarness.TradeColumns + "\nR1,T1,SELL,Equity,100,10.01,0.00,0.00,1001.00");

    // An unresolved explanation keeps the measured difference and says why it is unresolved.
    [Fact]
    public void An_explanation_with_an_unknown_input_is_unresolved_with_its_own_cause_and_the_measured_difference()
    {
        var result = RunUnknownAccrued(2, UnknownAccruedDiff);

        var diff = Assert.Single(result.Entries.SelectMany(entry => entry.Diffs), diff => diff.Field.Name == "NetCash");
        Assert.Equal((FieldOutcome.Unresolved, UnresolvedCause.AttributionInputUnknown), (diff.Outcome, diff.Cause));
        Assert.Equal(1.00m, diff.Delta.Number);
        Assert.Empty(diff.AttributedTo);
    }

    [Fact]
    public void In_format_1_the_same_explanation_is_unavailable_and_net_cash_keeps_its_measured_outcome()
    {
        var result = RunUnknownAccrued(1, UnknownAccruedDiff);

        var diff = Assert.Single(result.Entries.SelectMany(entry => entry.Diffs), diff => diff.Field.Name == "NetCash");
        Assert.Equal((FieldOutcome.Break, UnresolvedCause.None), (diff.Outcome, diff.Cause));
        Assert.Empty(diff.AttributedTo);
    }

    // The measured outcome decides what is left unresolved: a difference the field's own tolerance already accepts stays accepted.
    [Fact]
    public void A_difference_the_fields_own_tolerance_accepts_stays_accepted_when_an_input_is_unknown()
    {
        var result = RunUnknownAccrued(2, "\"NetCash\": { \"tolerance\": { \"absolute\": 5 } }");

        Assert.Equal(FieldOutcome.WithinTolerance, SemanticsGroupAHarness.OutcomeOf(result, "NetCash"));
    }

    private static RootOutcomes Roots(params (string Field, FieldOutcome Outcome)[] roots) =>
        new(
            [.. roots.Select(root => new DiffStep(new FieldDeclaration(root.Field, FieldType.Decimal, FieldRole.Economic, 2), null, null, null, null))],
            [.. roots.Select(root => root.Outcome)]);

    private static RowContext Trade(Side side, string asset, string code, decimal? quantity = null, decimal? price = null, decimal? netCash = null)
    {
        var row = Blank(Blank(RowContext.Create(side.ToString(), side, new Dictionary<string, object?>(StringComparer.Ordinal)), "Accrued", FieldType.Decimal), "Fees", FieldType.Decimal);
        var withNumbers = new[] { ("Quantity", quantity), ("Price", price), ("NetCash", netCash) }
            .Aggregate(row, (current, pair) => pair.Item2 is { } value ? current.Write(pair.Item1, CanonicalCell.FromDecimal(value), "test", null, null) : Blank(current, pair.Item1, FieldType.Decimal));
        return Symbol(Symbol(withNumbers, "AssetClass", asset), "Side", code);
    }

    private static RowContext Accrued(RowContext row, decimal value) => row.Write("Accrued", CanonicalCell.FromDecimal(value), "test", null, null);

    private static RowContext Fees(RowContext row, decimal value) => row.Write("Fees", CanonicalCell.FromDecimal(value), "test", null, null);

    // A write over an equal cell keeps the old one, and two empty cells are equal whatever emptied them, so the old cell goes first.
    private static RowContext Blank(RowContext row, string field, FieldType type) => Without(row, field).Write(field, CanonicalCell.Null(type, EmptyReason.BlankInSource), "test", null, null);

    private static RowContext Unknown(RowContext row, string field, EmptyReason reason) => Without(row, field).Write(field, CanonicalCell.Null(FieldType.Decimal, reason), "test", null, null);

    private static RowContext Without(RowContext row, string field) => row with { Values = row.Values.Remove(field) };

    private static RowContext Symbol(RowContext row, string field, string value)
    {
        var (pool, interned) = row.Pool.InternSymbol(value);
        return row.WithPool(pool).Write(field, CanonicalCell.FromInterned(FieldType.Symbol, interned), "test", null, value);
    }
}
